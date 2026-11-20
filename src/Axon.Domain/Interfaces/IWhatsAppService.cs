namespace Axon.Domain.Interfaces;

public interface IWhatsAppService
{
    bool IsConfigured { get; }

    Task SendServiceOrderReadyAsync(string phoneNumber, string customerName, string orderNumber, string businessName);

    Task SendStatusUpdateAsync(string phoneNumber, string customerName, string orderNumber, string status, string businessName);
}
