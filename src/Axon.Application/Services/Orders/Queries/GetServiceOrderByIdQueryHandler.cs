using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public class GetServiceOrderByIdQueryHandler : IRequestHandler<GetServiceOrderByIdQuery, ServiceOrderDetailDto>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceOrderByIdQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceOrderDetailDto> Handle(GetServiceOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.InspectionPoints)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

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
                i.UnitPrice, i.TaxRate, i.LineSubtotal, i.LineTax, i.LineTotal, i.ShowOnReport))
            .ToList();

        var inspection = order.InspectionPoints
            .OrderBy(p => p.SortOrder)
            .Select(p => new ServiceOrderInspectionDto(
                p.Key, p.Label, p.IngresoResult.ToString(), p.IngresoObservation,
                p.EntregaResult.ToString(), p.EntregaObservation))
            .ToList();

        var allowedTransitions = order.AllowedNextStatuses().Select(s => s.ToString()).ToList();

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
            inspection,
            order.SaleId,
            order.RejectionReason,
            order.CancelReason,
            allowedTransitions,
            order.CreatedAt);
    }
}
