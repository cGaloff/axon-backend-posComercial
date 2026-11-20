namespace Axon.Application.Services.Alerts;

public interface IServiceOrderOverdueSweeper
{
    Task SweepAsync(CancellationToken cancellationToken);
}
