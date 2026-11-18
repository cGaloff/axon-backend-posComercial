namespace Axon.Domain.Entities.Services;

// Bitácora de cambios de estado de la orden (RF-26). from_status null = creación.
public class ServiceOrderStatusHistory
{
    public Guid Id { get; private set; }
    public Guid ServiceOrderId { get; private set; }
    public ServiceOrderStatus? FromStatus { get; private set; }
    public ServiceOrderStatus ToStatus { get; private set; }
    public Guid ChangedByUserId { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ServiceOrderStatusHistory()
    {
    }

    public static ServiceOrderStatusHistory Create(
        Guid serviceOrderId,
        ServiceOrderStatus? fromStatus,
        ServiceOrderStatus toStatus,
        Guid changedByUserId,
        string? note)
    {
        return new ServiceOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ServiceOrderId = serviceOrderId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedByUserId = changedByUserId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedAt = DateTime.UtcNow
        };
    }
}
