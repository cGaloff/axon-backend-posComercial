using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public class GetServiceOrderByIdQueryHandler : IRequestHandler<GetServiceOrderByIdQuery, ServiceOrderDetailDto>
{
    private const string TechnicianRole = "Técnico";

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserContext _currentUser;

    public GetServiceOrderByIdQueryHandler(IApplicationDbContext dbContext, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<ServiceOrderDetailDto> Handle(GetServiceOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.InspectionPoints)
            .Include(o => o.Payments)
            .Include(o => o.Refunds)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        if (_currentUser.IsInRole(TechnicianRole) && order.AssignedUserId != _currentUser.UserId)
            throw new DomainException("No tiene acceso a esta orden de servicio.");

        ServiceOrderAssignedUserDto? assignedUser = null;
        if (order.AssignedUserId is not null)
        {
            var fullName = await _dbContext.Users
                .Where(u => u.Id == order.AssignedUserId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken);

            if (fullName is not null)
            {
                assignedUser = new ServiceOrderAssignedUserDto(order.AssignedUserId.Value, fullName);
            }
        }

        var items = order.Items
            .Select(i => new ServiceOrderItemDto(
                i.Id, i.ItemType.ToString(), i.ProductId, i.Description, i.Quantity,
                i.UnitPrice, i.TaxRate, i.Discount, i.DiscountPercentage,
                i.LineSubtotal, i.LineTax, i.LineTotal, i.ShowOnReport))
            .ToList();

        var inspection = order.InspectionPoints
            .OrderBy(p => p.SortOrder)
            .Select(p => new ServiceOrderInspectionDto(
                p.Key, p.Label, p.IngresoResult.ToString(), p.IngresoObservation,
                p.EntregaResult.ToString(), p.EntregaObservation))
            .ToList();

        string? linkedOrderNumber = null;
        if (order.LinkedOrderId is not null)
        {
            linkedOrderNumber = await _dbContext.ServiceOrders
                .Where(o => o.Id == order.LinkedOrderId.Value)
                .Select(o => o.OrderNumber)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var warrantyExpiresAt = order.DeliveredAt is not null && order.WarrantyDays is not null
            ? order.DeliveredAt.Value.AddDays(order.WarrantyDays.Value)
            : (DateTime?)null;

        var allowedTransitions = order.AllowedNextStatuses().Select(s => s.ToString()).ToList();
        // Entregado llega por /deliver (no /transition), pero el frontend lo necesita
        // en allowedTransitions para mostrar el botón "Entregar y cobrar".
        if (order.Status is ServiceOrderStatus.Listo or ServiceOrderStatus.Rechazado)
        {
            allowedTransitions.Insert(0, ServiceOrderStatus.Entregado.ToString());
        }

        return new ServiceOrderDetailDto(
            order.Id,
            order.OrderNumber,
            order.Status.ToString(),
            new ServiceOrderCustomerDto(order.CustomerId, order.CustomerName, order.CustomerEmail, order.CustomerPhone),
            order.ReportedProblem,
            order.Diagnosis,
            new ServiceOrderEquipmentDto(
                order.EquipmentType, order.EquipmentBrand, order.EquipmentModel, order.EquipmentSerial,
                order.ReceivedAccessories, order.UnlockCode),
            order.ServiceAddress,
            order.Notes,
            assignedUser,
            order.ReceivedAt,
            order.PromisedAt,
            order.DeliveredAt,
            items,
            order.Subtotal,
            order.TaxTotal,
            order.Total,
            order.TotalPaid,
            order.BalanceDue,
            order.Payments
                .OrderBy(p => p.CreatedAt)
                .Select(p => new ServiceOrderPaymentDto(p.Id, p.Method.ToString(), p.Amount, p.Note, p.CreatedAt))
                .ToList(),
            order.Refunds
                .OrderBy(r => r.CreatedAt)
                .Select(r => new ServiceOrderRefundDto(r.Id, r.Method.ToString(), r.Amount, r.Note, r.CreatedAt))
                .ToList(),
            order.TotalRefunded,
            inspection,
            order.SaleId,
            order.PurchaseOrderId,
            order.RejectionReason,
            order.CancelReason,
            order.TechnicianNotes,
            order.WarrantyDays,
            warrantyExpiresAt,
            order.LinkedOrderId,
            linkedOrderNumber,
            allowedTransitions,
            order.CreatedAt);
    }
}
