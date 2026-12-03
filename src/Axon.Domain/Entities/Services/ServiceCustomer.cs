using Axon.Domain.Entities.Sales;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Directorio de clientes del negocio (nuevo en el módulo de servicios). Hoy el
// POS no tenía un directorio: el cliente se capturaba suelto en cada venta. Acá
// se guarda para reutilizar el contacto y ver el historial de órdenes.
public class ServiceCustomer
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public CustomerDocumentType? DocumentType { get; private set; }
    public string? DocumentNumber { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ServiceCustomer()
    {
    }

    public static ServiceCustomer Create(
        string name, string? documentNumber, string? email, string? phone,
        CustomerDocumentType? documentType = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("El nombre del cliente es obligatorio.");
        }

        return new ServiceCustomer
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            DocumentType = documentType,
            DocumentNumber = Normalize(documentNumber),
            Email = Normalize(email),
            Phone = Normalize(phone),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void UpdateContact(
        string name, string? documentNumber, string? email, string? phone,
        CustomerDocumentType? documentType = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("El nombre del cliente es obligatorio.");
        }

        Name = name.Trim();
        DocumentType = documentType;
        DocumentNumber = Normalize(documentNumber);
        Email = Normalize(email);
        Phone = Normalize(phone);
        UpdatedAt = DateTime.UtcNow;
    }

    public void Deactivate() => IsActive = false;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
