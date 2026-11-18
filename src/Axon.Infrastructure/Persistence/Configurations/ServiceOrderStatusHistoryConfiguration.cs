using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceOrderStatusHistoryConfiguration : IEntityTypeConfiguration<ServiceOrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<ServiceOrderStatusHistory> builder)
    {
        builder.ToTable("service_order_status_history");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();

        builder.HasIndex(h => h.ServiceOrderId);

        builder.Property(h => h.FromStatus)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(h => h.ToStatus)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(30);
    }
}
