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

    // Monto del descuento (valor neto, ya convertido si vino de %). Siempre >= 0.
    public decimal Discount { get; private set; }

    // Null si el descuento se ingresó como monto fijo. Si se dio como %
    // (ej. "10% de descuento"), se guarda solo para mostrarlo en el informe
    // — el cálculo real usa siempre Discount (monto).
    public decimal? DiscountPercentage { get; private set; }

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
        bool showOnReport = true,
        decimal discount = 0,
        decimal? discountPercentage = null)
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

        item.SetDetails(description, quantity, unitPrice, taxRate, showOnReport, discount, discountPercentage);
        return item;
    }

    public void SetDetails(string description, int quantity, decimal unitPrice, decimal taxRate, bool showOnReport,
        decimal discount = 0, decimal? discountPercentage = null)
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

        if (discount < 0)
        {
            throw new DomainException("El descuento no puede ser negativo.");
        }

        var grossSubtotal = Round(unitPrice * quantity);

        if (discount >= grossSubtotal)
        {
            throw new DomainException("El descuento no puede ser mayor o igual al subtotal de la línea.");
        }

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        TaxRate = taxRate;
        ShowOnReport = showOnReport;
        Discount = discount;
        DiscountPercentage = discountPercentage;

        LineSubtotal = grossSubtotal - discount;
        LineTax = Round(LineSubtotal * taxRate / 100m);
        LineTotal = LineSubtotal + LineTax;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
