using Axon.Domain.Entities;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;

namespace Axon.Domain.Interfaces;

public interface IPdfService
{
    // cashierName es un dato resuelto por el caller (Sale solo guarda CreatedBy
    // como Guid) — se pasa ya resuelto para no acoplar el generador de PDF a
    // IApplicationDbContext.
    byte[] GenerateSaleReceipt(Sale sale, TenantConfig config, string cashierName);

    // Informe del servicio realizado (distinto de la factura): ficha de
    // inspección ingreso/entrega, trabajos y repuestos visibles, totales.
    // technicianName se pasa ya resuelto (la orden guarda solo el Guid).
    byte[] GenerateServiceOrderReport(ServiceOrder order, TenantConfig config, string technicianName);
}
