using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceOrderItemConfiguration : IEntityTypeConfiguration<ServiceOrderItem>
{
    public void Configure(EntityTypeBuilder<ServiceOrderItem> builder)
    {
        builder.ToTable("service_order_items");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.HasIndex(i => i.ServiceOrderId);

        builder.Property(i => i.ItemType)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(i => i.Description).IsRequired().HasMaxLength(300);
        builder.Property(i => i.UnitPrice).HasColumnType("decimal(12,2)");
        builder.Property(i => i.TaxRate).HasColumnType("decimal(9,4)").HasDefaultValue(0m);
        builder.Property(i => i.Discount).HasColumnType("decimal(12,2)").HasDefaultValue(0m);
        builder.Property(i => i.DiscountPercentage).HasColumnType("decimal(9,4)");
        builder.Property(i => i.LineSubtotal).HasColumnType("decimal(12,2)");
        builder.Property(i => i.LineTax).HasColumnType("decimal(12,2)");
        builder.Property(i => i.LineTotal).HasColumnType("decimal(12,2)");
    }
}
