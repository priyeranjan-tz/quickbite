using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Entities;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public const string UniqueEmailIndex = "ux_customers_email_normalized";

    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.FullName).IsRequired().HasMaxLength(Customer.FullNameMaxLength);
        builder.Property(c => c.Email).IsRequired().HasMaxLength(Customer.EmailMaxLength);
        builder.Property(c => c.EmailNormalized).IsRequired().HasMaxLength(Customer.EmailMaxLength);
        builder.Property(c => c.Phone).IsRequired().HasMaxLength(Customer.PhoneLength);
        builder.Property(c => c.JoinedAt).IsRequired();

        // The database, not just the application, guarantees one customer per email (case-insensitively).
        builder.HasIndex(c => c.EmailNormalized).IsUnique().HasDatabaseName(UniqueEmailIndex);
    }
}
