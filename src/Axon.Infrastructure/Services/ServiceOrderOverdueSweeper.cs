using Axon.Application.Interfaces;
using Axon.Application.Services.Alerts;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Axon.Infrastructure.Services;

// Busca órdenes vencidas (PromisedAt < ahora, estado abierto) y envía
// notificaciones. Ejecuta dentro de un scope de tenant ya fijado.
public class ServiceOrderOverdueSweeper : IServiceOrderOverdueSweeper
{
    private static readonly ServiceOrderStatus[] ClosedStatuses =
    {
        ServiceOrderStatus.Entregado, ServiceOrderStatus.Cerrado, ServiceOrderStatus.Cancelado
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly IEmailService _emailService;
    private readonly IWhatsAppService _whatsAppService;
    private readonly ITenantConfigRepository _tenantConfigRepository;
    private readonly ILogger<ServiceOrderOverdueSweeper> _logger;

    public ServiceOrderOverdueSweeper(
        IApplicationDbContext dbContext,
        IEmailService emailService,
        IWhatsAppService whatsAppService,
        ITenantConfigRepository tenantConfigRepository,
        ILogger<ServiceOrderOverdueSweeper> logger)
    {
        _dbContext = dbContext;
        _emailService = emailService;
        _whatsAppService = whatsAppService;
        _tenantConfigRepository = tenantConfigRepository;
        _logger = logger;
    }

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var config = await _tenantConfigRepository.GetAsync();
        if (config is null || !config.ServicesEnabled) return;

        var now = DateTime.UtcNow;

        var overdue = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.PromisedAt != null
                && o.PromisedAt < now
                && !ClosedStatuses.Contains(o.Status))
            .Select(o => new
            {
                o.OrderNumber,
                o.CustomerName,
                o.CustomerEmail,
                o.CustomerPhone,
                o.AssignedUserId,
                o.PromisedAt
            })
            .ToListAsync(cancellationToken);

        if (overdue.Count == 0) return;

        var businessName = config.BusinessName;

        foreach (var order in overdue)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(order.CustomerPhone) && _whatsAppService.IsConfigured)
                {
                    await _whatsAppService.SendStatusUpdateAsync(
                        order.CustomerPhone, order.CustomerName, order.OrderNumber,
                        "Vencida — estamos priorizando su orden", businessName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo enviar alerta de vencimiento para {OrderNumber}", order.OrderNumber);
            }
        }

        _logger.LogInformation("SLA sweep: {Count} órdenes vencidas encontradas para {Business}",
            overdue.Count, businessName);
    }
}
