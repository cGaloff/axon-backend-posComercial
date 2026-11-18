using System.Net;
using System.Text.RegularExpressions;

namespace Axon.Application.Services.Orders;

// Arma un enlace wa.me con el mensaje de "orden lista" (WhatsApp asistido): el
// técnico lo toca para enviar desde su propio WhatsApp. No requiere proveedor.
public static partial class WhatsAppLink
{
    public static (string? Link, bool HasPhone) Build(string? phone, string businessName, string orderNumber)
    {
        var digits = OnlyDigits(phone);
        if (string.IsNullOrEmpty(digits))
        {
            return (null, false);
        }

        var message = $"Hola, tu orden {orderNumber} en {businessName} ya está lista para recoger.";
        var link = $"https://wa.me/{digits}?text={WebUtility.UrlEncode(message)}";
        return (link, true);
    }

    private static string OnlyDigits(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : NonDigits().Replace(value, string.Empty);

    [GeneratedRegex("[^0-9]")]
    private static partial Regex NonDigits();
}
