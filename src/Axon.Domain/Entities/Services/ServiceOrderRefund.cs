using Axon.Domain.Entities.Sales;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Reembolso registrado al cancelar una orden que tenía abonos/anticipos.
// Cada refund indica cuánto se devolvió y por qué método; la suma de los
// refunds debe cubrir TotalPaid al momento de cancelar.
public class ServiceOrderRefund
{
    public Guid Id { get; private set; }
    public Guid ServiceOrderId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public string? Note { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ServiceOrderRefund()
    {
    }

    public static ServiceOrderRefund Create(Guid serviceOrderId, PaymentMethod method, decimal amount, string? note, Guid createdBy)
    {
        if (amount <= 0)
        {
            throw new DomainException("El monto del reembolso debe ser mayor a cero.");
        }

        return new ServiceOrderRefund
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
