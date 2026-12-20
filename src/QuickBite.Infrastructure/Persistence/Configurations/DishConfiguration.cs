using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    public void Configure(EntityTypeBuilder<Dish> builder)
    {
        builder.ToTable("dishes", t =>
            t.HasCheckConstraint("ck_dishes_price_range", "\"Price\" > 0 AND \"Price\" <= 10000"));

        builder.HasKey(d => d.Id);
        builder.Ignore(d => d.DomainEvents);

        builder.Property(d => d.Name).IsRequired().HasMaxLength(Dish.NameMaxLength);
        builder.Property(d => d.Description).HasMaxLength(Dish.DescriptionMaxLength);

        // Money is a value object stored in the same single "Price" column as before.
        builder.MapMoney(d => d.Price, "Price");

        builder.Property(d => d.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.IsAvailable).IsRequired().HasDefaultValue(true);

        // US-15: the DEFAULT false is what upgrades the rows that already exist in production.
        builder.Property(d => d.IsVegetarian).IsRequired().HasDefaultValue(false);

        // A dish points at its restaurant by id only. Dishes are never deleted (US-07 AC2),
        // so there is no cascade from the restaurant either.
        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(d => d.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.RestaurantId, d.Name });
    }
}
