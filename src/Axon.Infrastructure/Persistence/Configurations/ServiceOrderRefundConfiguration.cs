using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceOrderRefundConfiguration : IEntityTypeConfiguration<ServiceOrderRefund>
{
    public void Configure(EntityTypeBuilder<ServiceOrderRefund> builder)
    {
        builder.ToTable("service_order_refunds");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.HasIndex(r => r.ServiceOrderId);

        builder.Property(r => r.Method)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(r => r.Amount).HasColumnType("decimal(12,2)");
        builder.Property(r => r.Note).HasMaxLength(300);
    }
}
