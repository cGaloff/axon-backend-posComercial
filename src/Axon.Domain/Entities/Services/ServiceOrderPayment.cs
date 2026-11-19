using Axon.Domain.Entities.Sales;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Abono/anticipo registrado sobre la orden antes de la entrega. Al entregar,
// los abonos se trasladan a la venta como pagos, y el cliente paga solo el
// saldo. Reutiliza el catálogo de métodos de pago de ventas.
public class ServiceOrderPayment
{
    public Guid Id { get; private set; }
    public Guid ServiceOrderId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public string? Note { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ServiceOrderPayment()
    {
    }

    public static ServiceOrderPayment Create(Guid serviceOrderId, PaymentMethod method, decimal amount, string? note, Guid createdBy)
    {
        if (amount <= 0)
        {
            throw new DomainException("El monto del abono debe ser mayor a cero.");
        }

        return new ServiceOrderPayment
        {
            Id = Guid.NewGuid(),
            ServiceOrderId = serviceOrderId,
            Method = method,
            Amount = amount,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };
    }
}
