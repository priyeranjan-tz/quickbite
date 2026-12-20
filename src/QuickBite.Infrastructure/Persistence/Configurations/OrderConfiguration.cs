using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", t =>
        {
            t.HasCheckConstraint("ck_orders_total", "\"Total\" = \"Subtotal\" + \"DeliveryFee\"");
            t.HasCheckConstraint("ck_orders_amounts_non_negative", "\"Subtotal\" >= 0 AND \"DeliveryFee\" >= 0");
            // A reason/time may only exist on a cancelled order. (The reverse is not required: legacy cancelled orders have none.)
            t.HasCheckConstraint("ck_orders_cancellation_data",
                "(\"CancellationReason\" IS NULL AND \"CancelledAt\" IS NULL) OR \"Status\" = 'Cancelled'");
        });
        builder.HasKey(o => o.Id);
        builder.Ignore(o => o.DomainEvents);

        builder.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(20);

        // Money value objects, each stored in the same decimal(12,2) column as before.
        builder.MapMoney(o => o.Subtotal, "Subtotal");
        builder.MapMoney(o => o.DeliveryFee, "DeliveryFee");
        builder.MapMoney(o => o.Total, "Total");

        builder.Property(o => o.PlacedAt).IsRequired();
        builder.Property(o => o.StatusChangedAt).IsRequired();

        // US-16: both nullable - orders cancelled before Sprint 2 stay valid with neither (AC4).
        builder.Property(o => o.CancellationReason).HasMaxLength(Order.CancellationReasonMaxLength);
        builder.Property(o => o.CancelledAt);

        // Optimistic concurrency using PostgreSQL's built-in xmin system column: if two requests change the same
        // order at once, the second SaveChanges fails and becomes a 409 instead of silently overwriting.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        // Order history is permanent (business constraint): deleting a customer or restaurant is blocked
        // by the database while they still have orders; nothing cascades. The order knows them by id only.
        builder.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(o => o.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(o => o.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        // The lines are inside the aggregate: private list, read-only property, always loaded with the order.
        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade); // lines only ever disappear together with their order
        builder.Navigation(o => o.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);

        // Serves "my orders, newest first" (US-12) and the optional status filter.
        builder.HasIndex(o => new { o.CustomerId, o.PlacedAt });
        builder.HasIndex(o => o.RestaurantId);
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", t =>
        {
            t.HasCheckConstraint("ck_order_items_quantity", "\"Quantity\" BETWEEN 1 AND 10");
            t.HasCheckConstraint("ck_order_items_line_total", "\"LineTotal\" = \"UnitPrice\" * \"Quantity\"");
        });
        builder.HasKey(i => i.Id);

        builder.Property(i => i.DishName).IsRequired().HasMaxLength(Dish.NameMaxLength);
        builder.MapMoney(i => i.UnitPrice, "UnitPrice");
        builder.MapQuantity(i => i.Quantity, "Quantity");
        builder.MapMoney(i => i.LineTotal, "LineTotal");

        // Dishes are never deleted, so the reference is always valid; Restrict makes that explicit.
        builder.HasOne<Dish>()
            .WithMany()
            .HasForeignKey(i => i.DishId)
            .OnDelete(DeleteBehavior.Restrict);

        // A dish may be on an order only once (US-10 AC3), enforced here as well as in validation.
        builder.HasIndex(i => new { i.OrderId, i.DishId }).IsUnique();
    }
}
