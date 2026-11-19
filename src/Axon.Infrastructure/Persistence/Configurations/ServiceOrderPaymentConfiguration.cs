using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceOrderPaymentConfiguration : IEntityTypeConfiguration<ServiceOrderPayment>
{
    public void Configure(EntityTypeBuilder<ServiceOrderPayment> builder)
    {
        builder.ToTable("service_order_payments");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasIndex(p => p.ServiceOrderId);

        builder.Property(p => p.Method)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(p => p.Amount).HasColumnType("decimal(12,2)");
        builder.Property(p => p.Note).HasMaxLength(300);
    }
}
