using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Entities;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("restaurants");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).IsRequired().HasMaxLength(Restaurant.NameMaxLength);
        builder.Property(r => r.City).IsRequired().HasMaxLength(Restaurant.CityMaxLength);
        builder.Property(r => r.IsOpen).IsRequired().HasDefaultValue(false);
        builder.Property(r => r.JoinedAt).IsRequired();

        builder.HasIndex(r => r.City);
    }
}
