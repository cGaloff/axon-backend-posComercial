using System.Net;
using System.Text.RegularExpressions;

namespace Axon.Application.Services.Orders;

// Arma un enlace wa.me con el mensaje de "orden lista" (WhatsApp asistido): el
// técnico lo toca para enviar desde su propio WhatsApp. No requiere proveedor.
public static partial class WhatsAppLink
{
    public const string DefaultTemplate = "Hola {nombre}, tu orden {orden} en {negocio} ya está lista para recoger.";

    public static (string? Link, bool HasPhone) Build(string? phone, string businessName, string orderNumber,
        string? customerName = null, string? customTemplate = null, string? pdfUrl = null)
    {
        var digits = OnlyDigits(phone);
        if (string.IsNullOrEmpty(digits))
        {
            return (null, false);
        }

        var template = string.IsNullOrWhiteSpace(customTemplate) ? DefaultTemplate : customTemplate;
        var message = template
            .Replace("{nombre}", customerName ?? "cliente")
            .Replace("{orden}", orderNumber)
            .Replace("{negocio}", businessName);

        if (!string.IsNullOrWhiteSpace(pdfUrl))
        {
            message += $"\n\nInforme: {pdfUrl}";
        }

        var link = $"https://wa.me/{digits}?text={WebUtility.UrlEncode(message)}";
        return (link, true);
    }

    private static string OnlyDigits(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : NonDigits().Replace(value, string.Empty);

    [GeneratedRegex("[^0-9]")]
    private static partial Regex NonDigits();
}
