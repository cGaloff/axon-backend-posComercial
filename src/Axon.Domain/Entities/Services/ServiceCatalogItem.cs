using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Ítem del catálogo de servicios frecuentes (mano de obra predefinida).
// "Cambio de pantalla A54 = $80.000", "Fumigación estándar = $120.000".
// Al agregar una línea de mano de obra a la orden, el frontend puede
// seleccionar de este catálogo para llenar descripción y precio sugerido.
public class ServiceCatalogItem
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal DefaultPrice { get; private set; }
    public decimal TaxRate { get; private set; }
    public string? Category { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ServiceCatalogItem()
    {
    }

    public static ServiceCatalogItem Create(string name, decimal defaultPrice, decimal taxRate = 0, string? description = null, string? category = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("El nombre del servicio es obligatorio.");
        }

        if (defaultPrice < 0)
        {
            throw new DomainException("El precio no puede ser negativo.");
        }

        return new ServiceCatalogItem
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DefaultPrice = defaultPrice,
            TaxRate = taxRate,
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Update(string name, decimal defaultPrice, decimal taxRate, string? description, string? category)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("El nombre del servicio es obligatorio.");
        }

        if (defaultPrice < 0)
        {
            throw new DomainException("El precio no puede ser negativo.");
        }

        Name = name.Trim();
        DefaultPrice = defaultPrice;
        TaxRate = taxRate;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        UpdatedAt = DateTime.UtcNow;
    }
}
