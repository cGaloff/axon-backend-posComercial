using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderWhatsappLinkDto(string? WhatsappLink, bool HasPhone);

public record GetServiceOrderWhatsappLinkQuery(Guid OrderId) : IRequest<ServiceOrderWhatsappLinkDto>;

public class GetServiceOrderWhatsappLinkQueryHandler
    : IRequestHandler<GetServiceOrderWhatsappLinkQuery, ServiceOrderWhatsappLinkDto>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ITenantContext _tenantContext;

    public GetServiceOrderWhatsappLinkQueryHandler(IApplicationDbContext dbContext, ITenantContext tenantContext)
    {
        _dbContext = dbContext;
        _tenantContext = tenantContext;
    }

    public async Task<ServiceOrderWhatsappLinkDto> Handle(GetServiceOrderWhatsappLinkQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var businessName = string.IsNullOrWhiteSpace(_tenantContext.BusinessName)
            ? "nuestro taller"
            : _tenantContext.BusinessName;

        var (link, hasPhone) = WhatsAppLink.Build(order.CustomerPhone, businessName, order.OrderNumber);

        return new ServiceOrderWhatsappLinkDto(link, hasPhone);
    }
}
