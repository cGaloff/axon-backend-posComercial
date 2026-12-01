using Axon.Application.Services.Alerts;
using Axon.Infrastructure.MultiTenant;
using Axon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Axon.Infrastructure.BackgroundServices;

// Barre periódicamente TODOS los tenants activos buscando órdenes de servicio
// vencidas y enviando alertas. Misma arquitectura del sweep de suscripciones:
// la lógica vive en IServiceOrderOverdueSweeper (testeable sin timer); esta
// clase solo es el reloj y la iteración de tenants.
public class ServiceOrderOverdueBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ServiceOrderOverdueBackgroundService> _logger;

    public ServiceOrderOverdueBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<ServiceOrderOverdueBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = int.TryParse(_configuration["Services:OverdueCheckIntervalMinutes"], out var m)
            ? m
            : 60;

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        do
        {
            try
            {
                await SweepAllTenantsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falló el barrido de órdenes vencidas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SweepAllTenantsAsync(CancellationToken ct)
    {
        var tenants = Array.Empty<(string Slug, string SchemaName, string BusinessName)>();

        using (var masterScope = _scopeFactory.CreateScope())
        {
            var masterDb = masterScope.ServiceProvider.GetRequiredService<AppDbContext>();
            tenants = (await masterDb.Tenants
                .AsNoTracking()
                .Where(t => t.IsActive)
                .Select(t => new { t.Slug, t.SchemaName, t.BusinessName })
                .ToListAsync(ct))
                .Select(t => (t.Slug, t.SchemaName, t.BusinessName))
                .ToArray();
        }

        foreach (var (slug, schema, business) in tenants)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var tenantCtx = scope.ServiceProvider.GetRequiredService<TenantContext>();
                tenantCtx.SetTenant(slug, schema, business);

                var sweeper = scope.ServiceProvider.GetRequiredService<IServiceOrderOverdueSweeper>();
                await sweeper.SweepAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Error en sweep de órdenes vencidas para tenant {Slug}", slug);
            }
        }
    }
}
