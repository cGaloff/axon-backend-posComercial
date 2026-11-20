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

        // El dominio asigna el Guid en su factory; EF no lo genera.
        builder.Property(o => o.Id).ValueGeneratedNever();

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

        builder.Property(o => o.Version).IsConcurrencyToken().HasDefaultValue(0);

        builder.Property(o => o.Subtotal).HasColumnType("decimal(12,2)").HasDefaultValue(0m);
        builder.Property(o => o.TaxTotal).HasColumnType("decimal(12,2)").HasDefaultValue(0m);
        builder.Property(o => o.Total).HasColumnType("decimal(12,2)").HasDefaultValue(0m);

        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.CustomerId);
        builder.HasIndex(o => o.AssignedUserId);

        // Hijos como entidades relacionadas (no owned): la orden se carga y muta
        // varias veces (agregar líneas, registrar inspección, cambiar estado),
        // y ese patrón con owned types no es soportado por el proveedor InMemory
        // de las pruebas. FK no nula => quitar un hijo de la colección lo borra
        // (cascade).
        builder.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.InspectionPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.History).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(o => o.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.ServiceOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.InspectionPoints)
            .WithOne()
            .HasForeignKey(p => p.ServiceOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.History)
            .WithOne()
            .HasForeignKey(h => h.ServiceOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.Payments)
            .WithOne()
            .HasForeignKey(p => p.ServiceOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(o => o.Refunds).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(o => o.Refunds)
            .WithOne()
            .HasForeignKey(r => r.ServiceOrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
