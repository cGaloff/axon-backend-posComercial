using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record GetServiceOrderReportQuery(Guid OrderId) : IRequest<byte[]>;

public class GetServiceOrderReportQueryHandler : IRequestHandler<GetServiceOrderReportQuery, byte[]>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IPdfService _pdfService;
    private readonly ITenantConfigRepository _tenantConfigRepository;

    public GetServiceOrderReportQueryHandler(
        IApplicationDbContext dbContext, IPdfService pdfService, ITenantConfigRepository tenantConfigRepository)
    {
        _dbContext = dbContext;
        _pdfService = pdfService;
        _tenantConfigRepository = tenantConfigRepository;
    }

    public async Task<byte[]> Handle(GetServiceOrderReportQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.InspectionPoints)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var config = await _tenantConfigRepository.GetAsync()
            ?? throw new DomainException("Configuración del negocio no encontrada.");

        var technicianName = order.AssignedUserId is null
            ? string.Empty
            : await _dbContext.Users
                .Where(u => u.Id == order.AssignedUserId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return _pdfService.GenerateServiceOrderReport(order, config, technicianName);
    }
}
