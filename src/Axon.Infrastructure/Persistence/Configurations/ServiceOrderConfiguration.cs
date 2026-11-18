using Axon.Domain.Entities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axon.Infrastructure.Persistence.Configurations;

public class ServiceOrderConfiguration : IEntityTypeConfiguration<ServiceOrder>
{
    public void Configure(EntityTypeBuilder<ServiceOrder> builder)
    {
        builder.ToTable("service_orders");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.OrderNumber)
            .IsRequired()
            .HasMaxLength(30);

        builder.HasIndex(o => o.OrderNumber).IsUnique();

        builder.Property(o => o.Status)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(o => o.CustomerName).IsRequired().HasMaxLength(200);
        builder.Property(o => o.CustomerEmail).HasMaxLength(200);
        builder.Property(o => o.CustomerPhone).HasMaxLength(50);
        builder.Property(o => o.ReportedProblem).IsRequired();
        builder.Property(o => o.EquipmentType).HasMaxLength(50);
        builder.Property(o => o.EquipmentBrand).HasMaxLength(100);
        builder.Property(o => o.EquipmentModel).HasMaxLength(100);
        builder.Property(o => o.EquipmentSerial).HasMaxLength(100);
        builder.Property(o => o.UnlockCode).HasMaxLength(100);
        builder.Property(o => o.ServiceAddress).HasMaxLength(500);

        builder.Property(o => o.Subtotal).HasColumnType("decimal(12,2)").HasDefaultValue(0m);
        builder.Property(o => o.TaxTotal).HasColumnType("decimal(12,2)").HasDefaultValue(0m);
        builder.Property(o => o.Total).HasColumnType("decimal(12,2)").HasDefaultValue(0m);

        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.CustomerId);
        builder.HasIndex(o => o.AssignedUserId);

        builder.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.InspectionPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.History).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(o => o.Items, items =>
        {
            items.ToTable("service_order_items");
            items.WithOwner().HasForeignKey(i => i.ServiceOrderId);
            items.HasKey(i => i.Id);

            items.Property(i => i.ItemType)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(20);

            items.Property(i => i.Description).IsRequired().HasMaxLength(300);
            items.Property(i => i.UnitPrice).HasColumnType("decimal(12,2)");
            items.Property(i => i.TaxRate).HasColumnType("decimal(9,4)").HasDefaultValue(0m);
            items.Property(i => i.LineSubtotal).HasColumnType("decimal(12,2)");
            items.Property(i => i.LineTax).HasColumnType("decimal(12,2)");
            items.Property(i => i.LineTotal).HasColumnType("decimal(12,2)");
        });

        builder.OwnsMany(o => o.InspectionPoints, points =>
        {
            points.ToTable("service_order_inspection_points");
            points.WithOwner().HasForeignKey(p => p.ServiceOrderId);
            points.HasKey(p => p.Id);

            points.Property(p => p.Key).IsRequired().HasMaxLength(50);
            points.Property(p => p.Label).IsRequired().HasMaxLength(100);

            points.Property(p => p.IngresoResult)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(20);

            points.Property(p => p.EntregaResult)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(20);

            points.Property(p => p.IngresoObservation).HasMaxLength(300);
            points.Property(p => p.EntregaObservation).HasMaxLength(300);
        });

        builder.OwnsMany(o => o.History, history =>
        {
            history.ToTable("service_order_status_history");
            history.WithOwner().HasForeignKey(h => h.ServiceOrderId);
            history.HasKey(h => h.Id);

            history.Property(h => h.FromStatus)
                .HasConversion<string>()
                .HasMaxLength(30);

            history.Property(h => h.ToStatus)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(30);
        });
    }
}
