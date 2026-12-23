using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ServeSphere.Domain.Entities;
using ServeSphere.Domain.Enums;

namespace ServeSphere.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();

    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresEnum<OrderStatus>(schema: "public", name: "order_status");

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(x => x.TenantId).HasName("tenants_pkey");
            entity.Property(x => x.TenantId)
                .HasColumnName("tenant_id")
                .HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Name).HasColumnName("name").IsRequired();
            entity.Property(x => x.Slug).HasColumnName("slug").IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("tenants_slug_key");
            ConfigureTimestamps(entity);
        });

        modelBuilder.Entity<User>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "users", "users_tenant_id_id_key");
            entity.Property(x => x.Email).HasColumnName("email").IsRequired();
            entity.Property(x => x.DisplayName).HasColumnName("display_name").IsRequired();
            entity.Property(x => x.PasswordHash).HasColumnName("password_hash");
            entity.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.HasAlternateKey(x => new { x.TenantId, x.Email }).HasName("users_tenant_email_key");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "roles", "roles_tenant_id_id_key");
            entity.Property(x => x.Name).HasColumnName("name").IsRequired();
            entity.Property(x => x.Description).HasColumnName("description");
            entity.HasAlternateKey(x => new { x.TenantId, x.Name }).HasName("roles_tenant_name_key");
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "user_roles", "user_roles_tenant_id_id_key");
            entity.Property(x => x.UserId).HasColumnName("user_id");
            entity.Property(x => x.RoleId).HasColumnName("role_id");
            entity.HasAlternateKey(x => new { x.TenantId, x.UserId, x.RoleId })
                .HasName("user_roles_tenant_user_role_key");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.UserId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.RoleId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "refresh_tokens", "refresh_tokens_tenant_id_id_key");
            entity.Property(x => x.UserId).HasColumnName("user_id");
            entity.Property(x => x.TokenHash).HasColumnName("token_hash").IsRequired();
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at")
                .HasColumnType("timestamp with time zone");
            entity.Property(x => x.RevokedAt).HasColumnName("revoked_at")
                .HasColumnType("timestamp with time zone");
            entity.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("refresh_tokens_token_hash_key");
            entity.HasIndex(x => new { x.TenantId, x.UserId })
                .HasDatabaseName("refresh_tokens_tenant_user_idx");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.UserId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Branch>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "branches", "branches_tenant_id_id_key");
            entity.Property(x => x.Name).HasColumnName("name").IsRequired();
            entity.Property(x => x.Address).HasColumnName("address");
            entity.Property(x => x.Timezone).HasColumnName("timezone").HasDefaultValue("Asia/Dubai");
            entity.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.HasAlternateKey(x => new { x.TenantId, x.Name }).HasName("branches_tenant_name_key");
        });

        modelBuilder.Entity<MenuCategory>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "menu_categories", "menu_categories_tenant_id_id_key");
            entity.Property(x => x.BranchId).HasColumnName("branch_id");
            entity.Property(x => x.NameEn).HasColumnName("name_en").IsRequired();
            entity.Property(x => x.NameAr).HasColumnName("name_ar").IsRequired();
            entity.Property(x => x.DescriptionEn).HasColumnName("description_en");
            entity.Property(x => x.DescriptionAr).HasColumnName("description_ar");
            entity.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.HasIndex(x => new { x.TenantId, x.BranchId })
                .HasDatabaseName("menu_categories_tenant_branch_idx");
        });

        modelBuilder.Entity<MenuItem>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "menu_items", "menu_items_tenant_id_id_key");
            entity.Property(x => x.CategoryId).HasColumnName("category_id");
            entity.Property(x => x.NameEn).HasColumnName("name_en").IsRequired();
            entity.Property(x => x.NameAr).HasColumnName("name_ar").IsRequired();
            entity.Property(x => x.DescriptionEn).HasColumnName("description_en");
            entity.Property(x => x.DescriptionAr).HasColumnName("description_ar");
            entity.Property(x => x.Price).HasColumnName("price").HasPrecision(12, 2);
            entity.Property(x => x.Currency).HasColumnName("currency").HasColumnType("character(3)").HasDefaultValue("AED");
            entity.Property(x => x.IsAvailable).HasColumnName("is_available").HasDefaultValue(true);
            entity.HasIndex(x => new { x.TenantId, x.CategoryId })
                .HasDatabaseName("menu_items_tenant_category_idx");
            entity.HasOne<MenuCategory>()
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.CategoryId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "orders", "orders_tenant_id_id_key");
            entity.Property(x => x.BranchId).HasColumnName("branch_id");
            entity.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
            entity.Property(x => x.Status).HasColumnName("status").HasColumnType("public.order_status")
                .HasDefaultValue(OrderStatus.Pending).IsConcurrencyToken();
            entity.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").IsRequired();
            entity.Property(x => x.RequestHash).HasColumnName("request_hash");
            entity.Property(x => x.Notes).HasColumnName("notes");
            entity.Property(x => x.TotalAmount).HasColumnName("total_amount")
                .HasPrecision(12, 2).HasDefaultValue(0);
            entity.Property(x => x.Currency).HasColumnName("currency").HasColumnType("character(3)")
                .HasDefaultValue("AED");
            entity.HasAlternateKey(x => new { x.TenantId, x.IdempotencyKey })
                .HasName("orders_tenant_idempotency_key");
            entity.HasIndex(x => new { x.TenantId, x.BranchId, x.CreatedAt })
                .HasDatabaseName("orders_tenant_branch_created_idx");
            entity.HasIndex(x => new { x.TenantId, x.CustomerUserId, x.CreatedAt })
                .HasDatabaseName("orders_tenant_customer_created_idx");
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt })
                .HasDatabaseName("orders_tenant_status_created_idx");
            entity.HasOne(x => x.CustomerUser)
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.CustomerUserId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "order_items", "order_items_tenant_id_id_key");
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.MenuItemId).HasColumnName("menu_item_id");
            entity.Property(x => x.NameEn).HasColumnName("name_en").IsRequired();
            entity.Property(x => x.NameAr).HasColumnName("name_ar").IsRequired();
            entity.Property(x => x.Quantity).HasColumnName("quantity");
            entity.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasColumnName("line_total").HasPrecision(12, 2);
            entity.Property(x => x.Currency).HasColumnName("currency").HasColumnType("character(3)")
                .HasDefaultValue("AED");
            entity.HasIndex(x => new { x.TenantId, x.OrderId }).HasDatabaseName("order_items_tenant_order_idx");
            entity.HasIndex(x => new { x.TenantId, x.MenuItemId })
                .HasDatabaseName("order_items_tenant_menu_item_idx");
            entity.HasOne(x => x.Order)
                .WithMany(x => x.Items)
                .HasForeignKey(x => new { x.TenantId, x.OrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.MenuItem)
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.MenuItemId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            ConfigureTenantScopedEntity(entity, "payments", "payments_tenant_id_id_key");
            entity.Property(x => x.OrderId).HasColumnName("order_id");
            entity.Property(x => x.Provider).HasColumnName("provider").IsRequired();
            entity.Property(x => x.ProviderReference).HasColumnName("provider_reference");
            entity.Property(x => x.Status).HasColumnName("status").HasDefaultValue("pending");
            entity.Property(x => x.Amount).HasColumnName("amount").HasPrecision(12, 2);
            entity.Property(x => x.Currency).HasColumnName("currency").HasColumnType("character(3)")
                .HasDefaultValue("AED");
            entity.HasIndex(x => new { x.TenantId, x.OrderId }).HasDatabaseName("payments_tenant_order_idx");
            entity.HasIndex(x => new { x.TenantId, x.Provider, x.ProviderReference })
                .IsUnique()
                .HasFilter("provider_reference IS NOT NULL")
                .HasDatabaseName("payments_tenant_provider_reference_key");
            entity.HasOne(x => x.Order)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => new { x.TenantId, x.OrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.NoAction);
        });

        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigureTenantScopedEntity<TEntity>(
        EntityTypeBuilder<TEntity> entity,
        string tableName,
        string tenantIdIdKeyName)
        where TEntity : TenantScopedEntity
    {
        entity.ToTable(tableName);
        entity.HasKey(x => x.Id).HasName($"{tableName}_pkey");
        entity.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName(tenantIdIdKeyName);
        entity.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        entity.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
        ConfigureTimestamps(entity);
    }

    private static void ConfigureTimestamps<TEntity>(EntityTypeBuilder<TEntity> entity)
        where TEntity : class
    {
        entity.Property<DateTimeOffset>("CreatedAt")
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()");
        entity.Property<DateTimeOffset>("UpdatedAt")
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAddOrUpdate();
    }
}
