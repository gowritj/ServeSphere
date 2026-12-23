using Microsoft.EntityFrameworkCore;
using ServeSphere.Domain.Entities;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Tests;

public sealed class AppDbContextModelTests
{
    [Fact]
    public void EntitiesMapToTheSqlSchema()
    {
        using var context = CreateContext();
        var model = context.Model;

        Assert.Equal("tenants", model.FindEntityType(typeof(Tenant))!.GetTableName());
        Assert.Equal("tenant_id", model.FindEntityType(typeof(Tenant))!
            .FindProperty(nameof(Tenant.TenantId))!.GetColumnName());

        Assert.Equal("menu_categories", model.FindEntityType(typeof(MenuCategory))!.GetTableName());
        Assert.Equal("name_ar", model.FindEntityType(typeof(MenuCategory))!
            .FindProperty(nameof(MenuCategory.NameAr))!.GetColumnName());

        Assert.Equal("menu_items", model.FindEntityType(typeof(MenuItem))!.GetTableName());
        Assert.Equal("description_ar", model.FindEntityType(typeof(MenuItem))!
            .FindProperty(nameof(MenuItem.DescriptionAr))!.GetColumnName());

        Assert.Equal("public.order_status", model.FindEntityType(typeof(Order))!
            .FindProperty(nameof(Order.Status))!.GetColumnType());
        Assert.Equal("request_hash", model.FindEntityType(typeof(Order))!
            .FindProperty(nameof(Order.RequestHash))!.GetColumnName());
        Assert.Equal("name_en", model.FindEntityType(typeof(OrderItem))!
            .FindProperty(nameof(OrderItem.NameEn))!.GetColumnName());
        Assert.Equal(12, model.FindEntityType(typeof(Payment))!
            .FindProperty(nameof(Payment.Amount))!.GetPrecision());
        Assert.Equal(2, model.FindEntityType(typeof(Payment))!
            .FindProperty(nameof(Payment.Amount))!.GetScale());
    }

    [Fact]
    public void MenuItemCategoryRelationshipIncludesTenantId()
    {
        using var context = CreateContext();
        var entityType = context.Model.FindEntityType(typeof(MenuItem))!;
        var foreignKey = Assert.Single(entityType.GetForeignKeys(), key =>
            key.PrincipalEntityType.ClrType == typeof(MenuCategory));

        Assert.Equal(
            new[] { nameof(TenantScopedEntity.TenantId), nameof(MenuItem.CategoryId) },
            foreignKey.Properties.Select(property => property.Name));
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=servesphere")
            .Options;

        return new AppDbContext(options);
    }
}
