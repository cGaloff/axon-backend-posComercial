using Axon.Domain.Interfaces;

namespace Axon.Application.Tests.TestSupport;

public class FakeWhatsAppService : IWhatsAppService
{
    public bool IsConfigured => true;

    public string? LastPhoneNumber { get; private set; }
    public string? LastOrderNumber { get; private set; }

    public Task SendServiceOrderReadyAsync(string phoneNumber, string customerName, string orderNumber, string businessName)
    {
        LastPhoneNumber = phoneNumber;
        LastOrderNumber = orderNumber;
        return Task.CompletedTask;
    }

    public Task SendStatusUpdateAsync(string phoneNumber, string customerName, string orderNumber, string status, string businessName)
    {
        return Task.CompletedTask;
    }
}
