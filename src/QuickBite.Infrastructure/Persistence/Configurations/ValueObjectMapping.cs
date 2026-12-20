using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Infrastructure.Persistence.Configurations;

/// <summary>
/// How the Domain's value objects are stored. They map onto the same single columns the earlier plain
/// decimal/int properties used, so adopting them is not a schema change.
/// </summary>
internal static class ValueObjectMapping
{
    /// <summary>A required <see cref="Money"/> stored in one <c>decimal(12,2)</c> column.</summary>
    public static void MapMoney<TEntity>(
        this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, Money?>> property, string column)
        where TEntity : class
    {
        var money = builder.ComplexProperty(property);
        money.IsRequired();
        money.Property(m => m.Amount).HasColumnName(column).HasPrecision(12, 2);
    }

    /// <summary>A required <see cref="Quantity"/> stored in one integer column.</summary>
    public static void MapQuantity<TEntity>(
        this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, Quantity?>> property, string column)
        where TEntity : class
    {
        var quantity = builder.ComplexProperty(property);
        quantity.IsRequired();
        quantity.Property(q => q.Value).HasColumnName(column);
    }
}
