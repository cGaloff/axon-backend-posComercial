using System.Net.Http.Json;
using Axon.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Axon.Infrastructure.Services;

// Envía mensajes por la API de Meta Cloud (WhatsApp Business).
// Configuración necesaria en appsettings/env:
//   WhatsApp:PhoneNumberId   — ID del número de teléfono en Meta
//   WhatsApp:AccessToken     — token de acceso permanente
//   WhatsApp:TemplateNameReady   — nombre de la plantilla "orden lista" (default "service_order_ready")
//   WhatsApp:TemplateNameStatus  — nombre de la plantilla "cambio de estado" (default "service_order_status")
//   WhatsApp:Language        — código de idioma (default "es")
//
// Si WhatsApp:PhoneNumberId o WhatsApp:AccessToken están vacíos, el servicio
// se degrada a no-op (IsConfigured = false) y no falla.
public class WhatsAppService : IWhatsAppService
{
    private readonly HttpClient _httpClient;
    private readonly string? _phoneNumberId;
    private readonly string? _accessToken;
    private readonly string _templateReady;
    private readonly string _templateStatus;
    private readonly string _language;
    private readonly ILogger<WhatsAppService> _logger;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_phoneNumberId) && !string.IsNullOrWhiteSpace(_accessToken);

    public WhatsAppService(HttpClient httpClient, IConfiguration configuration, ILogger<WhatsAppService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _phoneNumberId = configuration["WhatsApp:PhoneNumberId"];
        _accessToken = configuration["WhatsApp:AccessToken"];
        _templateReady = configuration["WhatsApp:TemplateNameReady"] ?? "service_order_ready";
        _templateStatus = configuration["WhatsApp:TemplateNameStatus"] ?? "service_order_status";
        _language = configuration["WhatsApp:Language"] ?? "es";
    }

    public async Task SendServiceOrderReadyAsync(string phoneNumber, string customerName, string orderNumber, string businessName)
    {
        if (!IsConfigured) return;

        var digits = NormalizePhone(phoneNumber);
        if (digits is null) return;

        await SendTemplateAsync(digits, _templateReady, new[]
        {
            new { type = "text", text = customerName },
            new { type = "text", text = orderNumber },
            new { type = "text", text = businessName }
        });
    }

    public async Task SendStatusUpdateAsync(string phoneNumber, string customerName, string orderNumber, string status, string businessName)
    {
        if (!IsConfigured) return;

        var digits = NormalizePhone(phoneNumber);
        if (digits is null) return;

        await SendTemplateAsync(digits, _templateStatus, new[]
        {
            new { type = "text", text = customerName },
            new { type = "text", text = orderNumber },
            new { type = "text", text = status },
            new { type = "text", text = businessName }
        });
    }

    private async Task SendTemplateAsync(string to, string templateName, object[] parameters)
    {
        try
        {
            var payload = new
            {
                messaging_product = "whatsapp",
                to,
                type = "template",
                template = new
                {
                    name = templateName,
                    language = new { code = _language },
                    components = new[]
                    {
                        new
                        {
                            type = "body",
                            parameters
                        }
                    }
                }
            };

            var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://graph.facebook.com/v21.0/{_phoneNumberId}/messages");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _accessToken);
            request.Content = JsonContent.Create(payload);

            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("WhatsApp API error {Status}: {Body}", response.StatusCode, body);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo enviar el mensaje de WhatsApp a {To}", to);
        }
    }

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());

        if (digits.Length < 10) return null;

        if (digits.Length == 10)
        {
            digits = "57" + digits;
        }

        return digits;
    }
}
