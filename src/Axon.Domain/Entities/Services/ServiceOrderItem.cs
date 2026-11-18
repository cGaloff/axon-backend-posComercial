using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Línea de una orden: repuesto (del inventario) o mano de obra. Precio y
// descripción son editables por el técnico (RF-17). ShowOnReport controla si la
// línea aparece en la cotización/informe que recibe el cliente (RF-19).
public class ServiceOrderItem
{
    public Guid Id { get; private set; }
    public Guid ServiceOrderId { get; private set; }
    public ServiceOrderItemType ItemType { get; private set; }

    // Null para mano de obra; obligatorio para repuesto (referencia a products).
    public Guid? ProductId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }

    // Snapshot del % de impuesto de la línea (0 = sin impuesto). Al entregar, la
    // venta real recalcula con el motor de impuestos; acá sirve para la
    // cotización y el informe.
    public decimal TaxRate { get; private set; }

    public decimal LineSubtotal { get; private set; }
    public decimal LineTax { get; private set; }
    public decimal LineTotal { get; private set; }

    public bool ShowOnReport { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ServiceOrderItem()
    {
    }

    public static ServiceOrderItem Create(
        Guid serviceOrderId,
        ServiceOrderItemType itemType,
        Guid? productId,
        string description,
        int quantity,
        decimal unitPrice,
        decimal taxRate = 0,
        bool showOnReport = true)
    {
        if (itemType == ServiceOrderItemType.Part && productId is null)
        {
            throw new DomainException("Un repuesto debe referenciar un producto del inventario.");
        }

        var item = new ServiceOrderItem
        {
            Id = Guid.NewGuid(),
            ServiceOrderId = serviceOrderId,
            ItemType = itemType,
            ProductId = itemType == ServiceOrderItemType.Part ? productId : null,
            ShowOnReport = showOnReport,
            CreatedAt = DateTime.UtcNow
        };

        item.SetDetails(description, quantity, unitPrice, taxRate, showOnReport);
        return item;
    }

    // Edición de la línea por el técnico (RF-17). Recalcula los montos.
    public void SetDetails(string description, int quantity, decimal unitPrice, decimal taxRate, bool showOnReport)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException("La descripción de la línea es obligatoria.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("La cantidad debe ser mayor a cero.");
        }

        if (unitPrice < 0)
        {
            throw new DomainException("El precio no puede ser negativo.");
        }

        if (taxRate < 0)
        {
            throw new DomainException("El impuesto no puede ser negativo.");
        }

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        TaxRate = taxRate;
        ShowOnReport = showOnReport;

        LineSubtotal = Round(unitPrice * quantity);
        LineTax = Round(LineSubtotal * taxRate / 100m);
        LineTotal = LineSubtotal + LineTax;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
