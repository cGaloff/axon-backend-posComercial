using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using TenantConfigEntity = Axon.Domain.Entities.TenantConfig;

namespace Axon.Application.Tests.TestSupport;

public class FakePdfService : IPdfService
{
    public byte[] GenerateSaleReceipt(Sale sale, TenantConfigEntity config, string cashierName) => Array.Empty<byte>();

    public byte[] GenerateServiceOrderReport(ServiceOrder order, TenantConfigEntity config, string technicianName) =>
        new byte[] { 1 };
}
