using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceInspectionPointConfiguration : IEntityTypeConfiguration<ServiceInspectionPoint>
{
    public void Configure(EntityTypeBuilder<ServiceInspectionPoint> builder)
    {
        builder.ToTable("service_order_inspection_points");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasIndex(p => p.ServiceOrderId);

        builder.Property(p => p.Key).IsRequired().HasMaxLength(50);
        builder.Property(p => p.Label).IsRequired().HasMaxLength(100);

        builder.Property(p => p.IngresoResult)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(p => p.EntregaResult)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(p => p.IngresoObservation).HasMaxLength(300);
        builder.Property(p => p.EntregaObservation).HasMaxLength(300);
    }
}
