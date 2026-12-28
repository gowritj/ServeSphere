using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ServeSphere.Application;
using ServeSphere.Domain.Entities;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Api;

public static class MenuEndpoints
{
    private const int MaximumPageSize = 100;
    private const decimal MaximumPrice = 9_999_999_999.99m;

    public static IEndpointRouteBuilder MapMenuEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/branches", async (AppDbContext db, ITenantProvider tenant, CancellationToken ct) =>
        {
            if (tenant.TenantId is not Guid id)
            {
                return Results.Forbid();
            }
            return Results.Ok(await db.Branches.AsNoTracking()
                .Where(branch => branch.TenantId == id && branch.IsActive)
                .OrderBy(branch => branch.Name)
                .Select(branch => new MenuBranchResponse(branch.Id, branch.Name))
                .ToArrayAsync(ct));
        }).RequireAuthorization(policy => policy.RequireRole("Customer", "Staff", "Manager", "Owner"))
          .Produces<MenuBranchResponse[]>();

        var menu = endpoints.MapGroup("/menu")
            .RequireAuthorization()
            .WithTags("Menu");

        menu.MapGet("/branches", async (AppDbContext db, ITenantProvider tenant, CancellationToken ct) =>
        {
            if (tenant.TenantId is not Guid id)
            {
                return Results.Forbid();
            }
            return Results.Ok(await db.Branches.AsNoTracking()
                .Where(branch => branch.TenantId == id)
                .OrderBy(branch => branch.Name)
                .Select(branch => new MenuBranchResponse(branch.Id, branch.Name))
                .ToArrayAsync(ct));
        }).RequireAuthorization("MenuAdmin").Produces<MenuBranchResponse[]>();

        var categories = menu.MapGroup("/categories");
        categories.MapGet("", async (
            Guid? branchId,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var result = await menuCache.GetOrCreateAsync(
                tenantId,
                branchId.HasValue ? $"categories:branch:{branchId:N}" : "categories",
                async token => await dbContext.MenuCategories
                    .AsNoTracking()
                    .Where(category => category.TenantId == tenantId
                        && (!branchId.HasValue || category.BranchId == branchId))
                    .OrderBy(category => category.SortOrder)
                    .ThenBy(category => category.NameEn)
                    .ThenBy(category => category.Id)
                    .Select(category => ToResponse(category))
                    .ToArrayAsync(token),
                cancellationToken);

            return Results.Ok(result);
        }).Produces<MenuCategoryResponse[]>();

        categories.MapPost("", async (
            MenuCategoryWriteRequest request,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (request.BranchId == Guid.Empty)
            {
                AddError(errors, nameof(request.BranchId), "BranchId must be a non-empty UUID.");
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(ToProblemErrors(errors));
            }

            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var branchExists = await dbContext.Branches.AnyAsync(
                branch => branch.TenantId == tenantId && branch.Id == request.BranchId,
                cancellationToken);
            if (!branchExists)
            {
                return Results.ValidationProblem(ProblemError(nameof(request.BranchId), "Branch was not found."));
            }

            var category = new MenuCategory
            {
                TenantId = tenantId,
                BranchId = request.BranchId!.Value,
                NameEn = request.NameEn,
                NameAr = request.NameAr,
                DescriptionEn = request.DescriptionEn,
                DescriptionAr = request.DescriptionAr,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive
            };
            dbContext.MenuCategories.Add(category);
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);

            return Results.Created($"/menu/categories/{category.Id}", ToResponse(category));
        })
        .RequireAuthorization("MenuAdmin");

        categories.MapPut("/{id:guid}", async (
            Guid id,
            MenuCategoryWriteRequest request,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var category = await dbContext.MenuCategories.SingleOrDefaultAsync(
                candidate => candidate.Id == id && candidate.TenantId == tenantId,
                cancellationToken);
            if (category is null)
            {
                return Results.NotFound();
            }

            var errors = Validate(request);
            if (request.BranchId == Guid.Empty)
            {
                AddError(errors, nameof(request.BranchId), "BranchId must be a non-empty UUID.");
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(ToProblemErrors(errors));
            }

            var branchExists = await dbContext.Branches.AnyAsync(
                branch => branch.TenantId == tenantId && branch.Id == request.BranchId,
                cancellationToken);
            if (!branchExists)
            {
                return Results.ValidationProblem(ProblemError(nameof(request.BranchId), "Branch was not found."));
            }

            category.BranchId = request.BranchId!.Value;
            category.NameEn = request.NameEn;
            category.NameAr = request.NameAr;
            category.DescriptionEn = request.DescriptionEn;
            category.DescriptionAr = request.DescriptionAr;
            category.SortOrder = request.SortOrder;
            category.IsActive = request.IsActive;
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);

            return Results.Ok(ToResponse(category));
        })
        .RequireAuthorization("MenuAdmin");

        categories.MapDelete("/{id:guid}", async (
            Guid id,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var category = await dbContext.MenuCategories.SingleOrDefaultAsync(
                candidate => candidate.Id == id && candidate.TenantId == tenantId,
                cancellationToken);
            if (category is null)
            {
                return Results.NotFound();
            }

            var hasItems = await dbContext.MenuItems.AnyAsync(
                item => item.TenantId == tenantId && item.CategoryId == category.Id,
                cancellationToken);
            if (hasItems)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Category cannot be deleted",
                    detail: "Delete or move the category's menu items first.");
            }

            dbContext.MenuCategories.Remove(category);
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);
            return Results.NoContent();
        })
        .RequireAuthorization("MenuAdmin");

        var items = menu.MapGroup("/items");
        items.MapGet("", async (
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken,
            Guid? branchId,
            Guid? categoryId,
            int? page,
            int? pageSize) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var pageNumber = page ?? 1;
            var requestedPageSize = pageSize ?? 20;
            var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (categoryId == Guid.Empty)
            {
                AddError(errors, nameof(categoryId), "CategoryId must be a non-empty UUID.");
            }
            if (pageNumber < 1)
            {
                AddError(errors, nameof(page), "Page must be greater than zero.");
            }
            if (requestedPageSize < 1 || requestedPageSize > MaximumPageSize)
            {
                AddError(errors, nameof(pageSize), $"PageSize must be between 1 and {MaximumPageSize}.");
            }
            if (pageNumber >= 1
                && requestedPageSize >= 1
                && (long)(pageNumber - 1) * requestedPageSize > int.MaxValue)
            {
                AddError(errors, nameof(page), "Page is too large.");
            }
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(ToProblemErrors(errors));
            }

            var branchKey = branchId.HasValue ? $":branch:{branchId:N}" : "";
            var categoryKey = categoryId?.ToString("N") ?? "all";
            var result = await menuCache.GetOrCreateAsync(
                tenantId,
                $"items:{categoryKey}:{pageNumber}:{requestedPageSize}{branchKey}",
                async token =>
                {
                    var query = dbContext.MenuItems
                        .AsNoTracking()
                        .Where(item => item.TenantId == tenantId);
                    if (branchId.HasValue)
                    {
                        query = query.Where(item => dbContext.MenuCategories.Any(category =>
                            category.TenantId == tenantId && category.Id == item.CategoryId
                            && category.BranchId == branchId));
                    }
                    if (categoryId.HasValue)
                    {
                        query = query.Where(item => item.CategoryId == categoryId.Value);
                    }

                    var totalCount = await query.CountAsync(token);
                    var pageItems = await query
                        .OrderBy(item => item.NameEn)
                        .ThenBy(item => item.Id)
                        .Skip((int)((long)(pageNumber - 1) * requestedPageSize))
                        .Take(requestedPageSize)
                        .Select(item => ToResponse(item))
                        .ToArrayAsync(token);

                    return new PagedResult<MenuItemResponse>(pageItems, pageNumber, requestedPageSize, totalCount);
                },
                cancellationToken);

            return Results.Ok(result);
        })
        .Produces<PagedResult<MenuItemResponse>>()
        .WithSummary("List menu items with optional category filtering and paging.");

        items.MapGet("/{id:guid}", async (
            Guid id,
            AppDbContext dbContext,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var item = await dbContext.MenuItems
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == id && candidate.TenantId == tenantId,
                    cancellationToken);
            return item is null ? Results.NotFound() : Results.Ok(ToResponse(item));
        });

        items.MapPost("", async (
            MenuItemWriteRequest request,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (request.CategoryId == Guid.Empty)
            {
                AddError(errors, nameof(request.CategoryId), "CategoryId must be a non-empty UUID.");
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(ToProblemErrors(errors));
            }

            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            if (!await CategoryExistsAsync(dbContext, tenantId, request.CategoryId!.Value, cancellationToken))
            {
                return Results.ValidationProblem(ProblemError(nameof(request.CategoryId), "Category was not found."));
            }

            var item = new MenuItem
            {
                TenantId = tenantId,
                CategoryId = request.CategoryId.Value,
                NameEn = request.NameEn,
                NameAr = request.NameAr,
                DescriptionEn = request.DescriptionEn,
                DescriptionAr = request.DescriptionAr,
                Price = request.Price!.Value,
                Currency = "AED",
                IsAvailable = request.IsAvailable
            };
            dbContext.MenuItems.Add(item);
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);

            return Results.Created($"/menu/items/{item.Id}", ToResponse(item));
        })
        .RequireAuthorization("MenuAdmin");

        items.MapPut("/{id:guid}", async (
            Guid id,
            MenuItemWriteRequest request,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var item = await dbContext.MenuItems.SingleOrDefaultAsync(
                candidate => candidate.Id == id && candidate.TenantId == tenantId,
                cancellationToken);
            if (item is null)
            {
                return Results.NotFound();
            }

            var errors = Validate(request);
            if (request.CategoryId == Guid.Empty)
            {
                AddError(errors, nameof(request.CategoryId), "CategoryId must be a non-empty UUID.");
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(ToProblemErrors(errors));
            }

            if (!await CategoryExistsAsync(dbContext, tenantId, request.CategoryId!.Value, cancellationToken))
            {
                return Results.ValidationProblem(ProblemError(nameof(request.CategoryId), "Category was not found."));
            }

            item.CategoryId = request.CategoryId.Value;
            item.NameEn = request.NameEn;
            item.NameAr = request.NameAr;
            item.DescriptionEn = request.DescriptionEn;
            item.DescriptionAr = request.DescriptionAr;
            item.Price = request.Price!.Value;
            item.Currency = "AED";
            item.IsAvailable = request.IsAvailable;
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);

            return Results.Ok(ToResponse(item));
        })
        .RequireAuthorization("MenuAdmin");

        items.MapDelete("/{id:guid}", async (
            Guid id,
            AppDbContext dbContext,
            TenantMenuCache menuCache,
            ITenantProvider tenantProvider,
            CancellationToken cancellationToken) =>
        {
            if (tenantProvider.TenantId is not Guid tenantId)
            {
                return Results.Forbid();
            }

            var item = await dbContext.MenuItems.SingleOrDefaultAsync(
                candidate => candidate.Id == id && candidate.TenantId == tenantId,
                cancellationToken);
            if (item is null)
            {
                return Results.NotFound();
            }

            var hasOrderHistory = await dbContext.OrderItems.AnyAsync(
                orderItem => orderItem.TenantId == tenantId && orderItem.MenuItemId == item.Id,
                cancellationToken);
            if (hasOrderHistory)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Menu item cannot be deleted",
                    detail: "Menu items with order history cannot be deleted.");
            }

            dbContext.MenuItems.Remove(item);
            await dbContext.SaveChangesAsync(cancellationToken);
            await menuCache.InvalidateTenantAsync(tenantId, CancellationToken.None);
            return Results.NoContent();
        })
        .RequireAuthorization("MenuAdmin");

        return endpoints;
    }

    private static async Task<bool> CategoryExistsAsync(
        AppDbContext dbContext,
        Guid tenantId,
        Guid categoryId,
        CancellationToken cancellationToken) =>
        await dbContext.MenuCategories.AnyAsync(
            category => category.TenantId == tenantId && category.Id == categoryId,
            cancellationToken);

    private static Dictionary<string, List<string>> Validate(object request)
    {
        var validationResults = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), validationResults, validateAllProperties: true);

        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var validationResult in validationResults)
        {
            var members = validationResult.MemberNames.DefaultIfEmpty(string.Empty);
            foreach (var member in members)
            {
                AddError(errors, member, validationResult.ErrorMessage ?? "The value is invalid.");
            }
        }

        if (request is MenuItemWriteRequest { Price: { } price } && decimal.Round(price, 2) != price)
        {
            AddError(errors, nameof(MenuItemWriteRequest.Price), "Price cannot have more than two decimal places.");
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

    private static Dictionary<string, string[]> ToProblemErrors(
        IDictionary<string, List<string>> errors) =>
        errors.ToDictionary(
            pair => JsonNamingPolicy.CamelCase.ConvertName(pair.Key),
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

    private static Dictionary<string, string[]> ProblemError(string key, string message) =>
        new(StringComparer.Ordinal)
        {
            [JsonNamingPolicy.CamelCase.ConvertName(key)] = [message]
        };

    private static MenuCategoryResponse ToResponse(MenuCategory category) =>
        new(category.Id, category.BranchId, category.NameEn, category.NameAr,
            category.DescriptionEn, category.DescriptionAr, category.SortOrder, category.IsActive);

    private static MenuItemResponse ToResponse(MenuItem item) =>
        new(
            item.Id,
            item.CategoryId,
            item.NameEn,
            item.NameAr,
            item.DescriptionEn,
            item.DescriptionAr,
            item.Price,
            item.Currency,
            item.IsAvailable);
}

public sealed class MenuCategoryWriteRequest
{
    [Required]
    public Guid? BranchId { get; init; }

    [Required]
    [StringLength(120)]
    public string NameEn { get; init; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string NameAr { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? DescriptionEn { get; init; }

    [StringLength(2000)]
    public string? DescriptionAr { get; init; }

    [Range(0, int.MaxValue)]
    public int SortOrder { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed class MenuItemWriteRequest
{
    [Required]
    public Guid? CategoryId { get; init; }

    [Required]
    [StringLength(200)]
    public string NameEn { get; init; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string NameAr { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? DescriptionEn { get; init; }

    [StringLength(2000)]
    public string? DescriptionAr { get; init; }

    [Required]
    [Range(typeof(decimal), "0", "9999999999.99")]
    public decimal? Price { get; init; }

    public bool IsAvailable { get; init; } = true;
}

public sealed record MenuBranchResponse(Guid Id, string Name);

public sealed record MenuCategoryResponse(
    Guid Id,
    Guid BranchId,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int SortOrder,
    bool IsActive);

public sealed record MenuItemResponse(
    Guid Id,
    Guid CategoryId,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    decimal Price,
    string Currency,
    bool IsAvailable);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
