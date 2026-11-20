using Axon.Domain.Entities.Sales;
using Axon.Domain.Entities.Services;

namespace Axon.Domain.Interfaces;

public interface IEmailService
{
    Task SendSaleReceiptAsync(string toEmail, string customerName, Sale sale, byte[] pdfBytes);

    // Aviso al cliente de que su orden de servicio está lista, con el informe
    // adjunto.
    Task SendServiceOrderReadyAsync(string toEmail, string customerName, ServiceOrder order, byte[] reportPdf);

    Task SendPasswordResetEmailAsync(string toEmail, string fullName, string resetLink);

    Task SendRegistrationVerificationCodeAsync(string toEmail, string businessName, string code);

    Task SendTrialReminderAsync(string toEmail, string businessName, int daysRemaining);

    Task SendTrialExpiredAsync(string toEmail, string businessName);

    Task SendEmailVerificationCodeAsync(string toEmail, string fullName, string code);
}
