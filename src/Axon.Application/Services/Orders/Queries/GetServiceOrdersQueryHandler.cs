using Axon.Application.Common.Models;
using Axon.Application.Interfaces;
using Axon.Application.Reports;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public class GetServiceOrdersQueryHandler
    : IRequestHandler<GetServiceOrdersQuery, PagedResult<ServiceOrderListItemDto>>
{
    private const string TechnicianRole = "Técnico";

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserContext _currentUser;

    public GetServiceOrdersQueryHandler(IApplicationDbContext dbContext, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<ServiceOrderListItemDto>> Handle(GetServiceOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.ServiceOrders.AsNoTracking();

        if (_currentUser.IsInRole(TechnicianRole))
        {
            query = query.Where(o => o.AssignedUserId == _currentUser.UserId);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(o => o.Status == request.Status.Value);
        }

        if (request.AssignedUserId.HasValue)
        {
            query = query.Where(o => o.AssignedUserId == request.AssignedUserId.Value);
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(o => o.CustomerId == request.CustomerId.Value);
        }

        // From/To son el día calendario en hora Colombia (igual que el historial
        // de ventas): se truncan y se expanden al día completo antes de UTC.
        if (request.From.HasValue)
        {
            var fromDate = ColombiaTime.ToUtc(request.From.Value.Date);
            query = query.Where(o => o.ReceivedAt >= fromDate);
        }

        if (request.To.HasValue)
        {
            var toDate = ColombiaTime.ToUtc(request.To.Value.Date.AddDays(1).AddTicks(-1));
            query = query.Where(o => o.ReceivedAt <= toDate);
        }

        if (request.Overdue)
        {
            var now = DateTime.UtcNow;
            query = query.Where(o => o.PromisedAt != null
                && o.PromisedAt < now
                && o.Status != ServiceOrderStatus.Entregado
                && o.Status != ServiceOrderStatus.Cerrado
                && o.Status != ServiceOrderStatus.Cancelado);
        }

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var pattern = $"%{request.Q.Trim()}%";
            query = query.Where(o =>
                EF.Functions.ILike(o.OrderNumber, pattern)
                || EF.Functions.ILike(o.CustomerName, pattern)
                || (o.CustomerPhone != null && EF.Functions.ILike(o.CustomerPhone, pattern))
                || (o.EquipmentBrand != null && EF.Functions.ILike(o.EquipmentBrand, pattern))
                || (o.EquipmentModel != null && EF.Functions.ILike(o.EquipmentModel, pattern)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(o => o.ReceivedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.Status,
                o.CustomerName,
                o.EquipmentType,
                o.EquipmentBrand,
                o.EquipmentModel,
                o.Total,
                o.ReceivedAt,
                o.PromisedAt,
                AssignedUserName = o.AssignedUserId == null
                    ? null
                    : _dbContext.Users.Where(u => u.Id == o.AssignedUserId).Select(u => u.FullName).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(o => new ServiceOrderListItemDto(
            o.Id,
            o.OrderNumber,
            o.Status.ToString(),
            o.CustomerName,
            BuildEquipmentLabel(o.EquipmentType, o.EquipmentBrand, o.EquipmentModel),
            o.AssignedUserName,
            o.Total,
            o.ReceivedAt,
            o.PromisedAt)).ToList();

        return new PagedResult<ServiceOrderListItemDto>(totalCount, request.Page, request.PageSize, items);
    }

    private static string? BuildEquipmentLabel(string? type, string? brand, string? model)
    {
        var parts = new[] { type, brand, model }.Where(p => !string.IsNullOrWhiteSpace(p));
        var label = string.Join(" ", parts);
        return string.IsNullOrWhiteSpace(label) ? null : label;
    }
}
