using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities.Services;

// Orden de servicio: el documento que sigue un trabajo desde que entra hasta que
// se entrega y se cobra. Las reglas de transición entre estados viven aquí, no
// en los controladores (igual que Sale/Tenant gobiernan sus propias reglas).
public class ServiceOrder
{
    private readonly List<ServiceOrderItem> _items = new();
    private readonly List<ServiceInspectionPoint> _inspectionPoints = new();
    private readonly List<ServiceOrderStatusHistory> _history = new();
    private readonly List<ServiceOrderPayment> _payments = new();
    private readonly List<ServiceOrderRefund> _refunds = new();

    // Transiciones válidas desde cada estado. "Entregado" NO está aquí: se llega
    // por Deliver() (genera la venta), no por ChangeStatus().
    private static readonly IReadOnlyDictionary<ServiceOrderStatus, ServiceOrderStatus[]> AllowedTransitions =
        new Dictionary<ServiceOrderStatus, ServiceOrderStatus[]>
        {
            [ServiceOrderStatus.Recibido] = new[] { ServiceOrderStatus.EnDiagnostico, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.EnDiagnostico] = new[] { ServiceOrderStatus.Cotizado, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.Cotizado] = new[] { ServiceOrderStatus.Aprobado, ServiceOrderStatus.Rechazado, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.Aprobado] = new[] { ServiceOrderStatus.EnReparacion, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.Rechazado] = new[] { ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.EnReparacion] = new[] { ServiceOrderStatus.EsperaRepuesto, ServiceOrderStatus.Listo, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.EsperaRepuesto] = new[] { ServiceOrderStatus.EnReparacion, ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.Listo] = new[] { ServiceOrderStatus.Cancelado },
            [ServiceOrderStatus.Entregado] = new[] { ServiceOrderStatus.Cerrado },
            [ServiceOrderStatus.Cerrado] = Array.Empty<ServiceOrderStatus>(),
            [ServiceOrderStatus.Cancelado] = Array.Empty<ServiceOrderStatus>()
        };

    public Guid Id { get; private set; }
    public string OrderNumber { get; private set; } = string.Empty;
    public ServiceOrderStatus Status { get; private set; }

    public Guid? CustomerId { get; private set; }
    // Copia del contacto al crear la orden (RF-05): el informe histórico no
    // cambia si el cliente edita luego sus datos en el directorio.
    public string CustomerName { get; private set; } = string.Empty;
    public string? CustomerEmail { get; private set; }
    public string? CustomerPhone { get; private set; }

    public string ReportedProblem { get; private set; } = string.Empty;
    public string? Diagnosis { get; private set; }

    // Equipo opcional. EquipmentType referencia una plantilla de inspección.
    public string? EquipmentType { get; private set; }
    public string? EquipmentBrand { get; private set; }
    public string? EquipmentModel { get; private set; }
    public string? EquipmentSerial { get; private set; }
    public string? ReceivedAccessories { get; private set; }
    // PIN/patrón de desbloqueo del equipo si hace falta probarlo (RF-14).
    // NUNCA contraseñas de cuentas del cliente.
    public string? UnlockCode { get; private set; }

    // Para servicios sin equipo (fumigación, carpintería).
    public string? ServiceAddress { get; private set; }
    public string? Notes { get; private set; }

    public Guid? AssignedUserId { get; private set; }

    public DateTime ReceivedAt { get; private set; }
    public DateTime? PromisedAt { get; private set; }
    public DateTime? DeliveredAt { get; private set; }

    public decimal Subtotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal Total { get; private set; }

    // Venta generada al entregar (RF-30). Null hasta la entrega.
    public Guid? SaleId { get; private set; }

    public string? RejectionReason { get; private set; }
    public string? CancelReason { get; private set; }

    // Observaciones del técnico sobre el trabajo realizado.
    public string? TechnicianNotes { get; private set; }

    // Garantía y reingreso: días de garantía post-entrega y orden origen.
    public int? WarrantyDays { get; private set; }
    public Guid? LinkedOrderId { get; private set; }

    // Orden de compra vinculada (repuesto en espera).
    public Guid? PurchaseOrderId { get; private set; }

    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    // Token de concurrencia optimista: cada cambio lo incrementa (ver Touch).
    // Dos operaciones concurrentes sobre la misma orden (p. ej. doble entrega)
    // hacen que la segunda falle en vez de duplicar venta/stock.
    public int Version { get; private set; }

    public IReadOnlyList<ServiceOrderItem> Items => _items;
    public IReadOnlyList<ServiceInspectionPoint> InspectionPoints => _inspectionPoints;
    public IReadOnlyList<ServiceOrderStatusHistory> History => _history;
    public IReadOnlyList<ServiceOrderPayment> Payments => _payments;
    public IReadOnlyList<ServiceOrderRefund> Refunds => _refunds;

    // Abonos acumulados (antes de la entrega). Después de entregar, la venta captura
    // todos los pagos (abonos + saldo): TotalPaid = Total y BalanceDue = 0.
    public decimal TotalPaid => SaleId.HasValue ? Total : _payments.Sum(p => p.Amount);
    public decimal TotalRefunded => _refunds.Sum(r => r.Amount);
    public decimal BalanceDue => SaleId.HasValue ? 0 : Total - _payments.Sum(p => p.Amount);

    private ServiceOrder()
    {
    }

    public static ServiceOrder Create(
        long sequenceNumber,
        Guid createdBy,
        string reportedProblem,
        string customerName,
        Guid? customerId = null,
        string? customerEmail = null,
        string? customerPhone = null,
        string? equipmentType = null,
        string? equipmentBrand = null,
        string? equipmentModel = null,
        string? equipmentSerial = null,
        string? receivedAccessories = null,
        string? unlockCode = null,
        string? serviceAddress = null,
        string? notes = null,
        DateTime? promisedAt = null,
        Guid? assignedUserId = null,
        IEnumerable<(string Key, string Label)>? inspectionPoints = null)
    {
        if (string.IsNullOrWhiteSpace(reportedProblem))
        {
            throw new DomainException("El problema reportado es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(customerName))
        {
            throw new DomainException("El nombre del cliente es obligatorio.");
        }

        var order = new ServiceOrder
        {
            Id = Guid.NewGuid(),
            OrderNumber = $"OS-{sequenceNumber:D6}",
            Status = ServiceOrderStatus.Recibido,
            CustomerId = customerId,
            CustomerName = customerName.Trim(),
            CustomerEmail = Normalize(customerEmail),
            CustomerPhone = Normalize(customerPhone),
            ReportedProblem = reportedProblem.Trim(),
            EquipmentType = Normalize(equipmentType),
            EquipmentBrand = NormalizeBrand(equipmentBrand),
            EquipmentModel = Normalize(equipmentModel),
            EquipmentSerial = Normalize(equipmentSerial),
            ReceivedAccessories = Normalize(receivedAccessories),
            UnlockCode = Normalize(unlockCode),
            ServiceAddress = Normalize(serviceAddress),
            Notes = Normalize(notes),
            AssignedUserId = assignedUserId,
            ReceivedAt = DateTime.UtcNow,
            PromisedAt = promisedAt,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };

        var sort = 0;
        foreach (var (key, label) in inspectionPoints ?? Enumerable.Empty<(string, string)>())
        {
            order._inspectionPoints.Add(ServiceInspectionPoint.Create(order.Id, key, label, sort++));
        }

        order._history.Add(ServiceOrderStatusHistory.Create(
            order.Id, fromStatus: null, ServiceOrderStatus.Recibido, createdBy, note: null));

        return order;
    }

    public void SetDiagnosis(string diagnosis)
    {
        EnsureEditable();

        if (string.IsNullOrWhiteSpace(diagnosis))
        {
            throw new DomainException("El diagnóstico no puede estar vacío.");
        }

        Diagnosis = diagnosis.Trim();
        Touch();
    }

    public void SetTechnicianNotes(string? technicianNotes)
    {
        EnsureEditable();
        TechnicianNotes = Normalize(technicianNotes);
        Touch();
    }

    public void AssignTechnician(Guid userId)
    {
        EnsureEditable();
        AssignedUserId = userId;
        Touch();
    }

    // Corrige la cabecera de la orden (contacto, equipo, fecha prometida, notas,
    // problema reportado) mientras no esté entregada. Los campos null se ignoran
    // (PATCH semántico): solo se actualizan los que se envían explícitamente.
    // Cambiar el tipo de equipo no re-genera la ficha ya existente.
    public void UpdateDetails(
        string? customerName,
        string? customerEmail,
        string? customerPhone,
        string? equipmentType,
        string? equipmentBrand,
        string? equipmentModel,
        string? equipmentSerial,
        string? receivedAccessories,
        string? unlockCode,
        string? serviceAddress,
        string? notes,
        DateTime? promisedAt,
        string? reportedProblem = null)
    {
        EnsureEditable();

        if (customerName is not null)
        {
            if (string.IsNullOrWhiteSpace(customerName))
                throw new DomainException("El nombre del cliente es obligatorio.");
            CustomerName = customerName.Trim();
        }

        if (reportedProblem is not null)
        {
            if (string.IsNullOrWhiteSpace(reportedProblem))
                throw new DomainException("El problema reportado no puede estar vacío.");
            ReportedProblem = reportedProblem.Trim();
        }

        CustomerEmail = Normalize(customerEmail);
        CustomerPhone = Normalize(customerPhone);
        EquipmentType = Normalize(equipmentType);
        EquipmentBrand = NormalizeBrand(equipmentBrand);
        EquipmentModel = Normalize(equipmentModel);
        EquipmentSerial = Normalize(equipmentSerial);
        ReceivedAccessories = Normalize(receivedAccessories);
        UnlockCode = Normalize(unlockCode);
        ServiceAddress = Normalize(serviceAddress);
        Notes = Normalize(notes);
        PromisedAt = promisedAt;
        Touch();
    }

    public void AddItem(ServiceOrderItem item)
    {
        EnsureEditable();
        _items.Add(item);
        RecalculateTotals();
        Touch();
    }

    // Registra un abono/anticipo sobre la orden (antes de la entrega).
    public void RegisterPayment(ServiceOrderPayment payment)
    {
        EnsureEditable();
        _payments.Add(payment);
        Touch();
    }

    public void RemoveItem(Guid itemId)
    {
        EnsureEditable();

        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("La línea no existe en la orden.");

        _items.Remove(item);
        RecalculateTotals();
        Touch();
    }

    public void UpdateItem(Guid itemId, string description, int quantity, decimal unitPrice, decimal taxRate, bool showOnReport,
        decimal discount = 0, decimal? discountPercentage = null)
    {
        EnsureEditable();

        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("La línea no existe en la orden.");

        item.SetDetails(description, quantity, unitPrice, taxRate, showOnReport, discount, discountPercentage);
        RecalculateTotals();
        Touch();
    }

    // Agrega un punto de ficha a mano (para "genérico" o casos fuera de
    // plantilla). La clave debe ser única dentro de la orden.
    public void AddInspectionPoint(string key, string label)
    {
        EnsureEditable();

        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label))
        {
            throw new DomainException("El punto de inspección necesita clave y etiqueta.");
        }

        if (_inspectionPoints.Any(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException($"Ya existe un punto de inspección con la clave '{key}'.");
        }

        var sortOrder = _inspectionPoints.Count == 0 ? 0 : _inspectionPoints.Max(p => p.SortOrder) + 1;
        _inspectionPoints.Add(ServiceInspectionPoint.Create(Id, key, label, sortOrder));
        Touch();
    }

    public void RecordInspectionIngreso(string pointKey, InspectionResult result, string? observation) =>
        FindPoint(pointKey).RecordIngreso(result, observation);

    public void RecordInspectionEntrega(string pointKey, InspectionResult result, string? observation) =>
        FindPoint(pointKey).RecordEntrega(result, observation);

    // Transición genérica entre estados (menos la entrega, que es Deliver()).
    public void ChangeStatus(ServiceOrderStatus toStatus, Guid byUserId, string? note = null)
    {
        if (toStatus == ServiceOrderStatus.Entregado)
        {
            throw new DomainException("La entrega se registra con Deliver(), no con un cambio de estado.");
        }

        EnsureTransitionAllowed(toStatus);

        switch (toStatus)
        {
            case ServiceOrderStatus.Cotizado:
                if (string.IsNullOrWhiteSpace(Diagnosis))
                {
                    throw new DomainException("No se puede cotizar sin un diagnóstico.");
                }

                if (_items.Count == 0)
                {
                    throw new DomainException("No se puede cotizar una orden sin líneas.");
                }

                break;

            case ServiceOrderStatus.Rechazado:
                if (string.IsNullOrWhiteSpace(note))
                {
                    throw new DomainException("El rechazo de la cotización requiere un motivo.");
                }

                RejectionReason = note.Trim();
                break;

            case ServiceOrderStatus.EsperaRepuesto:
                if (string.IsNullOrWhiteSpace(note))
                {
                    throw new DomainException("Pasar a espera de repuesto requiere una nota.");
                }

                break;

            case ServiceOrderStatus.Cancelado:
                if (string.IsNullOrWhiteSpace(note))
                {
                    throw new DomainException("La cancelación requiere un motivo.");
                }

                if (TotalPaid > 0)
                {
                    throw new DomainException(
                        "La orden tiene abonos por devolver. Usa el flujo de cancelación con reembolso.");
                }

                CancelReason = note.Trim();
                break;
        }

        ApplyTransition(toStatus, byUserId, note);
    }

    // Entrega: genera la venta (el handler la crea y pasa su id), descuenta stock
    // (en el handler) y deja constancia. Solo desde Listo o Rechazado (devolución
    // con posible cobro de diagnóstico).
    public void Deliver(Guid saleId, Guid byUserId, string? note = null, int? warrantyDays = null)
    {
        if (Status is not (ServiceOrderStatus.Listo or ServiceOrderStatus.Rechazado))
        {
            throw new DomainException($"No se puede entregar una orden en estado '{Status}'.");
        }

        if (_items.Count == 0)
        {
            throw new DomainException("No se puede entregar una orden sin líneas para cobrar.");
        }

        SaleId = saleId;
        DeliveredAt = DateTime.UtcNow;
        if (warrantyDays is not null && warrantyDays > 0)
        {
            WarrantyDays = warrantyDays;
        }

        ApplyTransition(ServiceOrderStatus.Entregado, byUserId, note);
    }

    public void LinkPurchaseOrder(Guid purchaseOrderId)
    {
        if (Status != ServiceOrderStatus.EsperaRepuesto)
        {
            throw new DomainException("Solo se puede vincular una OC en estado 'EsperaRepuesto'.");
        }

        PurchaseOrderId = purchaseOrderId;
        Touch();
    }

    public void SetWarranty(int days)
    {
        if (days <= 0)
        {
            throw new DomainException("Los días de garantía deben ser mayor a cero.");
        }

        WarrantyDays = days;
        Touch();
    }

    public bool IsWithinWarranty()
    {
        if (Status != ServiceOrderStatus.Entregado && Status != ServiceOrderStatus.Cerrado)
            return false;
        if (DeliveredAt is null || WarrantyDays is null)
            return false;
        return DateTime.UtcNow <= DeliveredAt.Value.AddDays(WarrantyDays.Value);
    }

    // Crea una orden de reingreso por garantía, vinculada a esta orden.
    public static ServiceOrder CreateWarrantyReentry(
        ServiceOrder originalOrder,
        long sequenceNumber,
        Guid createdBy,
        string reportedProblem)
    {
        if (originalOrder.Status is not (ServiceOrderStatus.Entregado or ServiceOrderStatus.Cerrado))
        {
            throw new DomainException("Solo se puede reingresar una orden que fue entregada o cerrada.");
        }

        if (!originalOrder.IsWithinWarranty())
        {
            throw new DomainException("La garantía de la orden original ha expirado.");
        }

        var order = Create(
            sequenceNumber, createdBy, reportedProblem,
            originalOrder.CustomerName,
            customerId: originalOrder.CustomerId,
            customerEmail: originalOrder.CustomerEmail,
            customerPhone: originalOrder.CustomerPhone,
            equipmentType: originalOrder.EquipmentType,
            equipmentBrand: originalOrder.EquipmentBrand,
            equipmentModel: originalOrder.EquipmentModel,
            equipmentSerial: originalOrder.EquipmentSerial,
            receivedAccessories: originalOrder.ReceivedAccessories,
            unlockCode: originalOrder.UnlockCode,
            inspectionPoints: originalOrder.EquipmentType is not null && InspectionTemplates.IsKnownType(originalOrder.EquipmentType)
                ? InspectionTemplates.PointsFor(originalOrder.EquipmentType)
                : null);

        order.LinkedOrderId = originalOrder.Id;

        return order;
    }

    // Cancelación con reembolso: para órdenes que ya tienen abonos registrados.
    // La suma de los reembolsos debe cubrir exactamente el TotalPaid.
    public void Cancel(Guid byUserId, string reason, IReadOnlyList<ServiceOrderRefund> refunds)
    {
        EnsureTransitionAllowed(ServiceOrderStatus.Cancelado);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("La cancelación requiere un motivo.");
        }

        if (TotalPaid > 0)
        {
            if (refunds.Count == 0)
            {
                throw new DomainException(
                    $"La orden tiene abonos por ${TotalPaid:N0}. Debes especificar cómo se devuelven.");
            }

            var totalRefund = refunds.Sum(r => r.Amount);
            if (Math.Abs(totalRefund - TotalPaid) > 0.01m)
            {
                throw new DomainException(
                    $"Los reembolsos ({totalRefund:N0}) no cubren los abonos ({TotalPaid:N0}).");
            }

            foreach (var refund in refunds)
            {
                _refunds.Add(refund);
            }
        }

        CancelReason = reason.Trim();
        ApplyTransition(ServiceOrderStatus.Cancelado, byUserId, reason);
    }

    public bool CanTransitionTo(ServiceOrderStatus toStatus) =>
        AllowedTransitions.TryGetValue(Status, out var targets) && targets.Contains(toStatus);

    public IReadOnlyList<ServiceOrderStatus> AllowedNextStatuses() =>
        AllowedTransitions.TryGetValue(Status, out var targets) ? targets : Array.Empty<ServiceOrderStatus>();

    // Catálogo de transiciones para el endpoint /statuses, de modo que el
    // frontend pinte los botones sin hardcodear la máquina de estados.
    public static IReadOnlyDictionary<ServiceOrderStatus, IReadOnlyList<ServiceOrderStatus>> TransitionCatalog() =>
        AllowedTransitions.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<ServiceOrderStatus>)kv.Value);

    private void ApplyTransition(ServiceOrderStatus toStatus, Guid byUserId, string? note)
    {
        var from = Status;
        Status = toStatus;
        _history.Add(ServiceOrderStatusHistory.Create(Id, from, toStatus, byUserId, note));
        Touch();
    }

    private void EnsureTransitionAllowed(ServiceOrderStatus toStatus)
    {
        if (!CanTransitionTo(toStatus))
        {
            throw new DomainException($"Transición inválida: de '{Status}' a '{toStatus}'.");
        }
    }

    // La orden se puede editar (líneas, diagnóstico, técnico) mientras no esté
    // entregada, cerrada ni cancelada.
    private void EnsureEditable()
    {
        if (Status is ServiceOrderStatus.Entregado or ServiceOrderStatus.Cerrado or ServiceOrderStatus.Cancelado)
        {
            throw new DomainException($"La orden en estado '{Status}' ya no se puede modificar.");
        }
    }

    private ServiceInspectionPoint FindPoint(string pointKey)
    {
        if (Status is ServiceOrderStatus.Cerrado or ServiceOrderStatus.Cancelado)
        {
            throw new DomainException($"La orden en estado '{Status}' ya no admite inspección.");
        }

        return _inspectionPoints.FirstOrDefault(p => string.Equals(p.Key, pointKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainException($"La ficha no tiene el punto '{pointKey}'.");
    }

    private void RecalculateTotals()
    {
        Subtotal = _items.Sum(i => i.LineSubtotal);
        TaxTotal = _items.Sum(i => i.LineTax);
        Total = Subtotal + TaxTotal;
    }

    private void Touch()
    {
        UpdatedAt = DateTime.UtcNow;
        Version++;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // La marca del equipo se normaliza a MAYÚSCULAS, igual que la de los
    // repuestos, para que el filtrado por marca sea consistente (RF-18).
    private static string? NormalizeBrand(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}
