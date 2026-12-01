using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record ServiceOrderWhatsappLinkDto(string? WhatsappLink, bool HasPhone, string MessageTemplate);

public record GetServiceOrderWhatsappLinkQuery(Guid OrderId) : IRequest<ServiceOrderWhatsappLinkDto>;

public class GetServiceOrderWhatsappLinkQueryHandler
    : IRequestHandler<GetServiceOrderWhatsappLinkQuery, ServiceOrderWhatsappLinkDto>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly ITenantConfigRepository _tenantConfigRepository;

    public GetServiceOrderWhatsappLinkQueryHandler(
        IApplicationDbContext dbContext,
        ITenantContext tenantContext,
        ITenantConfigRepository tenantConfigRepository)
    {
        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _tenantConfigRepository = tenantConfigRepository;
    }

    public async Task<ServiceOrderWhatsappLinkDto> Handle(GetServiceOrderWhatsappLinkQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var config = await _tenantConfigRepository.GetAsync();

        var businessName = string.IsNullOrWhiteSpace(_tenantContext.BusinessName)
            ? "nuestro taller"
            : _tenantContext.BusinessName;

        var template = config?.WhatsAppMessageTemplate;

        var (link, hasPhone) = WhatsAppLink.Build(
            order.CustomerPhone, businessName, order.OrderNumber,
            order.CustomerName, template);

        return new ServiceOrderWhatsappLinkDto(link, hasPhone, template ?? WhatsAppLink.DefaultTemplate);
    }
}
