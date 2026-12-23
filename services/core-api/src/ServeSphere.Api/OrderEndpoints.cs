using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using ServeSphere.Application;
using ServeSphere.Domain.Entities;
using ServeSphere.Domain.Enums;
using ServeSphere.Domain.Services;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Api;

public static class OrderEndpoints
{
    private const int MaximumPageSize = 100;
    private const decimal MaximumAmount = 9_999_999_999.99m;

    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var orders = endpoints.MapGroup("/orders")
            .RequireAuthorization()
            .WithTags("Orders");

        orders.MapPost("", CreateOrderAsync)
            .RequireAuthorization("OrderCreate");

        orders.MapGet("", ListOrdersAsync)
            .Produces<PagedResult<OrderResponse>>()
            .RequireAuthorization("OrderRead");

        orders.MapGet("/{id:guid}", GetOrderAsync)
            .RequireAuthorization("OrderRead");

        orders.MapPatch("/{id:guid}/status", UpdateOrderStatusAsync)
            .RequireAuthorization("OrderStatusUpdate");

        return endpoints;
    }

    private static async Task<IResult> CreateOrderAsync(
        CreateOrderRequest request,
        IOrderUpdatePublisher publisher,
        [FromHeader(Name = "Idempotency-Key"), Required] string? idempotencyKey,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId is not Guid tenantId)
        {
            return Results.Forbid();
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Results.ValidationProblem(ProblemError("idempotencyKey", "The Idempotency-Key header is required."));
        }

        var key = idempotencyKey.Trim();
        var errors = ValidateCreateRequest(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(ToProblemErrors(errors));
        }

        var isCustomer = principal.IsInRole("Customer");
        var isStaff = principal.IsInRole("Staff");
        var userId = GetUserId(principal);
        if (isCustomer && userId is null)
        {
            return Results.Forbid();
        }

        var customerUserId = isCustomer && !isStaff ? userId : null;
        var requestHash = ComputeRequestHash(request, customerUserId);

        // A retry may arrive after the menu or branch changed. Only look up
        // the key on a rejected request or after a unique constraint violation.
        async Task<IResult> ReplayOrRejectAsync(IResult rejection)
        {
            var existing = await LoadOrderAsync(dbContext, tenantId, key, cancellationToken);
            return existing is null ? rejection : ExistingOrderResult(existing, requestHash);
        }

        var branchId = request.BranchId!.Value;
        var branch = await dbContext.Branches.AsNoTracking().SingleOrDefaultAsync(
            candidate => candidate.TenantId == tenantId && candidate.Id == branchId,
            cancellationToken);
        if (branch is null)
        {
            return await ReplayOrRejectAsync(Results.NotFound());
        }
        if (!branch.IsActive)
        {
            return await ReplayOrRejectAsync(Results.ValidationProblem(ProblemError("branchId", "The selected branch is unavailable.")));
        }

        var requestedItems = request.Items!;
        var requestedIds = requestedItems.Select(item => item.MenuItemId).Distinct().ToArray();
        var menuItems = await dbContext.MenuItems.AsNoTracking()
            .Where(item => item.TenantId == tenantId
                && Enumerable.Contains(requestedIds, item.Id)
                && item.IsAvailable)
            .Join(
                dbContext.MenuCategories.AsNoTracking().Where(category =>
                    category.TenantId == tenantId && category.IsActive),
                item => new { item.TenantId, item.CategoryId },
                category => new { category.TenantId, CategoryId = category.Id },
                (item, category) => new { Item = item, category.BranchId })
            .Where(result => result.BranchId == branchId)
            .Select(result => result.Item)
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        if (menuItems.Count != requestedIds.Length)
        {
            return await ReplayOrRejectAsync(Results.ValidationProblem(ProblemError(
                "items",
                "One or more items are unknown, unavailable, or not available at the selected branch.")));
        }

        var total = OrderPricing.CalculateTotal(requestedItems.Select(item =>
            new OrderPricingLine(menuItems[item.MenuItemId].Price, item.Quantity)));
        if (total > MaximumAmount)
        {
            return await ReplayOrRejectAsync(Results.ValidationProblem(ProblemError("items", "The order total exceeds the supported amount.")));
        }

        var order = new Order
        {
            TenantId = tenantId,
            BranchId = branchId,
            CustomerUserId = customerUserId,
            Status = OrderStatus.Pending,
            IdempotencyKey = key,
            RequestHash = requestHash,
            Notes = request.Notes,
            TotalAmount = total,
            Currency = "AED"
        };
        foreach (var requestedItem in requestedItems)
        {
            var menuItem = menuItems[requestedItem.MenuItemId];
            var lineTotal = OrderPricing.CalculateLineTotal(menuItem.Price, requestedItem.Quantity);
            if (lineTotal > MaximumAmount)
            {
                return Results.ValidationProblem(ProblemError("items", "A line total exceeds the supported amount."));
            }

            order.Items.Add(new OrderItem
            {
                TenantId = tenantId,
                MenuItemId = menuItem.Id,
                NameEn = menuItem.NameEn,
                NameAr = menuItem.NameAr,
                Quantity = requestedItem.Quantity,
                UnitPrice = menuItem.Price,
                LineTotal = lineTotal,
                Currency = menuItem.Currency
            });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.Orders.Add(order);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await publisher.PublishAsync(tenantId, new OrderUpdated(order.Id, order.BranchId, ToStatus(order.Status)));
            return Results.Created($"/orders/{order.Id}", ToResponse(order));
        }
        catch (DbUpdateException exception) when (IsIdempotencyViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
            var winner = await LoadOrderAsync(dbContext, tenantId, key, cancellationToken);
            if (winner is null)
            {
                throw;
            }

            return ExistingOrderResult(winner, requestHash);
        }
    }

    private static async Task<IResult> GetOrderAsync(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId is not Guid tenantId)
        {
            return Results.Forbid();
        }

        var query = dbContext.Orders.AsNoTracking()
            .Where(order => order.TenantId == tenantId && order.Id == id);
        if (!IsStaff(principal))
        {
            var userId = GetUserId(principal);
            if (!principal.IsInRole("Customer") || userId is null)
            {
                return Results.Forbid();
            }

            query = query.Where(order => order.CustomerUserId == userId);
        }

        var order = await query.Include(candidate => candidate.Items)
            .SingleOrDefaultAsync(cancellationToken);
        return order is null ? Results.NotFound() : Results.Ok(ToResponse(order));
    }

    private static async Task<IResult> ListOrdersAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        CancellationToken cancellationToken,
        string? status,
        Guid? branchId,
        int? page,
        int? pageSize)
    {
        if (tenantProvider.TenantId is not Guid tenantId)
        {
            return Results.Forbid();
        }

        var pageNumber = page ?? 1;
        var requestedPageSize = pageSize ?? 20;
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (pageNumber < 1 || (long)(pageNumber - 1) * requestedPageSize > int.MaxValue)
        {
            AddError(errors, nameof(page), "Page must be a positive, supported number.");
        }
        if (requestedPageSize < 1 || requestedPageSize > MaximumPageSize)
        {
            AddError(errors, nameof(pageSize), $"PageSize must be between 1 and {MaximumPageSize}.");
        }

        OrderStatus parsedStatus = default;
        if (status is not null && !TryParseStatus(status, out parsedStatus))
        {
            AddError(errors, nameof(status), "Status is not a valid order status.");
        }
        if (branchId == Guid.Empty)
        {
            AddError(errors, nameof(branchId), "BranchId must be a non-empty UUID.");
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(ToProblemErrors(errors));
        }

        var query = dbContext.Orders.AsNoTracking().Where(order => order.TenantId == tenantId);
        if (IsStaff(principal))
        {
            if (branchId.HasValue)
            {
                query = query.Where(order => order.BranchId == branchId.Value);
            }
        }
        else
        {
            if (!principal.IsInRole("Customer") || GetUserId(principal) is not Guid userId)
            {
                return Results.Forbid();
            }

            query = query.Where(order => order.CustomerUserId == userId);
        }
        if (status is not null)
        {
            query = query.Where(order => order.Status == parsedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var result = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .Skip((int)((long)(pageNumber - 1) * requestedPageSize))
            .Take(requestedPageSize)
            .Include(order => order.Items)
            .ToArrayAsync(cancellationToken);

        return Results.Ok(new PagedResult<OrderResponse>(
            result.Select(ToResponse).ToArray(),
            pageNumber,
            requestedPageSize,
            totalCount));
    }

    private static async Task<IResult> UpdateOrderStatusAsync(
        Guid id,
        UpdateOrderStatusRequest request,
        IOrderUpdatePublisher publisher,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId is not Guid tenantId)
        {
            return Results.Forbid();
        }

        if (!TryParseStatus(request.Status, out var nextStatus))
        {
            return Results.ValidationProblem(ProblemError("status", "Status is not a valid order status."));
        }

        var query = dbContext.Orders.Where(order => order.TenantId == tenantId && order.Id == id);
        if (!IsStaff(principal))
        {
            var userId = GetUserId(principal);
            if (!principal.IsInRole("Customer") || userId is null)
            {
                return Results.Forbid();
            }
            query = query.Where(order => order.CustomerUserId == userId);
        }

        var order = await query.Include(candidate => candidate.Items)
            .SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return Results.NotFound();
        }

        var isStaff = IsStaff(principal);
        if (!OrderStateMachine.CanTransition(
            order.Status,
            nextStatus,
            principal.IsInRole("Customer"),
            isStaff))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Invalid order status transition",
                detail: $"An order cannot transition from '{ToStatus(order.Status)}' to '{ToStatus(nextStatus)}' for this role.");
        }

        order.Status = nextStatus;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Order status changed concurrently");
        }
        await publisher.PublishAsync(tenantId, new OrderUpdated(order.Id, order.BranchId, ToStatus(order.Status)));
        return Results.Ok(ToResponse(order));
    }

    private static async Task<Order?> LoadOrderAsync(
        AppDbContext dbContext,
        Guid tenantId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        await dbContext.Orders.AsNoTracking()
            .Include(order => order.Items)
            .SingleOrDefaultAsync(
                order => order.TenantId == tenantId && order.IdempotencyKey == idempotencyKey,
                cancellationToken);

    private static IResult ExistingOrderResult(Order order, string requestHash) =>
        string.Equals(order.RequestHash, requestHash, StringComparison.Ordinal)
            ? Results.Ok(ToResponse(order))
            : Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Idempotency key conflict",
                detail: "The Idempotency-Key has already been used with a different request.");

    private static bool IsIdempotencyViolation(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "orders_tenant_idempotency_key"
        };

    private static Guid? GetUserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : null;
    }

    private static bool IsStaff(ClaimsPrincipal principal) =>
        principal.IsInRole("Staff") || principal.IsInRole("Manager") || principal.IsInRole("Owner");

    private static string ComputeRequestHash(CreateOrderRequest request, Guid? customerUserId)
    {
        var canonicalRequest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            branchId = request.BranchId,
            customerUserId,
            notes = request.Notes,
            items = request.Items!.Select(item => new { item.MenuItemId, item.Quantity })
        });
        return Convert.ToHexString(SHA256.HashData(canonicalRequest));
    }

    private static Dictionary<string, List<string>> ValidateCreateRequest(CreateOrderRequest request)
    {
        var errors = Validate(request);
        if (request.BranchId is null || request.BranchId == Guid.Empty)
        {
            AddError(errors, nameof(request.BranchId), "BranchId must be a non-empty UUID.");
        }
        if (request.Items is null || request.Items.Count == 0)
        {
            AddError(errors, nameof(request.Items), "At least one item is required.");
        }
        else
        {
            for (var index = 0; index < request.Items.Count; index++)
            {
                var item = request.Items[index];
                if (item is null)
                {
                    AddError(errors, $"{nameof(request.Items)}[{index}]", "Item cannot be null.");
                    continue;
                }
                if (item.MenuItemId == Guid.Empty)
                {
                    AddError(errors, $"{nameof(request.Items)}[{index}].{nameof(item.MenuItemId)}",
                        "MenuItemId must be a non-empty UUID.");
                }
                if (item.Quantity is < 1 or > 50)
                {
                    AddError(errors, $"{nameof(request.Items)}[{index}].{nameof(item.Quantity)}",
                        "Quantity must be between 1 and 50.");
                }
            }
        }

        return errors;
    }

    private static Dictionary<string, List<string>> Validate(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var result in results)
        {
            foreach (var member in result.MemberNames.DefaultIfEmpty(string.Empty))
            {
                AddError(errors, member, result.ErrorMessage ?? "The value is invalid.");
            }
        }
        return errors;
    }

    private static void AddError(IDictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors.Add(key, messages);
        }
        messages.Add(message);
    }

    private static Dictionary<string, string[]> ToProblemErrors(IDictionary<string, List<string>> errors) =>
        errors.ToDictionary(
            pair => JsonNamingPolicy.CamelCase.ConvertName(pair.Key),
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

    private static Dictionary<string, string[]> ProblemError(string key, string message) =>
        new(StringComparer.Ordinal)
        {
            [JsonNamingPolicy.CamelCase.ConvertName(key)] = [message]
        };

    private static OrderResponse ToResponse(Order order) =>
        new(
            order.Id,
            order.BranchId,
            order.CustomerUserId,
            ToStatus(order.Status),
            order.TotalAmount,
            order.Currency.Trim(),
            order.Notes,
            order.Items.OrderBy(item => item.Id).Select(item => new OrderItemResponse(
                item.Id,
                item.MenuItemId,
                item.NameEn,
                item.NameAr,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal,
                item.Currency.Trim())).ToArray(),
            order.CreatedAt);

    private static string ToStatus(OrderStatus status) => status.ToString().ToLowerInvariant();

    private static bool TryParseStatus(string value, out OrderStatus status)
    {
        status = default;
        var isNamedStatus = Enum.GetNames<OrderStatus>()
            .Any(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase));
        return isNamedStatus && Enum.TryParse(value, ignoreCase: true, out status);
    }
}

public sealed class CreateOrderRequest
{
    [Required]
    public Guid? BranchId { get; init; }

    [Required]
    public List<CreateOrderItemRequest>? Items { get; init; }

    [StringLength(2000)]
    public string? Notes { get; init; }
}

public sealed class CreateOrderItemRequest
{
    [Required]
    public Guid MenuItemId { get; init; }

    [Range(1, 50)]
    public int Quantity { get; init; }
}

public sealed class UpdateOrderStatusRequest
{
    [Required]
    public string Status { get; init; } = string.Empty;
}

public sealed record OrderItemResponse(
    Guid Id,
    Guid MenuItemId,
    string NameEn,
    string NameAr,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string Currency);

public sealed record OrderResponse(
    Guid Id,
    Guid BranchId,
    Guid? CustomerUserId,
    string Status,
    decimal TotalAmount,
    string Currency,
    string? Notes,
    IReadOnlyList<OrderItemResponse> Items,
    DateTimeOffset CreatedAt);
