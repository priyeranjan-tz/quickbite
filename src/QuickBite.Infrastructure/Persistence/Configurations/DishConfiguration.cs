using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Entities;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    public void Configure(EntityTypeBuilder<Dish> builder)
    {
        builder.ToTable("dishes", t =>
            t.HasCheckConstraint("ck_dishes_price_range", "\"Price\" > 0 AND \"Price\" <= 10000"));

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Name).IsRequired().HasMaxLength(Dish.NameMaxLength);
        builder.Property(d => d.Description).HasMaxLength(Dish.DescriptionMaxLength);
        builder.Property(d => d.Price).IsRequired().HasPrecision(12, 2);
        builder.Property(d => d.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.IsAvailable).IsRequired().HasDefaultValue(true);

        // US-15: the DEFAULT false is what upgrades the rows that already exist in production.
        builder.Property(d => d.IsVegetarian).IsRequired().HasDefaultValue(false);

        // Dishes are never deleted (US-07 AC2), so there is no cascade from the restaurant either.
        builder.HasOne(d => d.Restaurant)
            .WithMany(r => r.Dishes)
            .HasForeignKey(d => d.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.RestaurantId, d.Name });
    }
}
