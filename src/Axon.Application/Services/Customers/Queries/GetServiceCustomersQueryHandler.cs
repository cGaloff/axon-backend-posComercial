using Axon.Application.Common.Models;
using Axon.Application.Interfaces;
using Axon.Domain.Entities.Sales;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Customers.Queries;

public class GetServiceCustomersQueryHandler : IRequestHandler<GetServiceCustomersQuery, PagedResult<ServiceCustomerDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceCustomersQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<ServiceCustomerDto>> Handle(GetServiceCustomersQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.ServiceCustomers.AsNoTracking();

        if (!request.IncludeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{request.Search.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Name, pattern)
                || (c.DocumentNumber != null && EF.Functions.ILike(c.DocumentNumber, pattern))
                || (c.Phone != null && EF.Functions.ILike(c.Phone, pattern)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var customers = await query
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.DocumentType, c.DocumentNumber, c.Email, c.Phone, c.IsActive, c.CreatedAt })
            .ToListAsync(cancellationToken);

        var customerIds = customers.Select(c => c.Id).ToList();

        var salesStats = await _dbContext.Sales
            .AsNoTracking()
            .Where(s => s.CustomerId != null && customerIds.Contains(s.CustomerId.Value)
                && s.Status == SaleStatus.Completed)
            .GroupBy(s => s.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Count = g.Count(),
                Total = g.Sum(s => s.Total),
                LastDate = g.Max(s => s.CreatedAt)
            })
            .ToListAsync(cancellationToken);

        var ordersStats = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.CustomerId != null && customerIds.Contains(o.CustomerId.Value))
            .GroupBy(o => o.CustomerId)
            .Select(g => new { CustomerId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var salesByCustomer = salesStats.ToDictionary(s => s.CustomerId!.Value);
        var ordersByCustomer = ordersStats.ToDictionary(o => o.CustomerId!.Value);

        var items = customers.Select(c =>
        {
            salesByCustomer.TryGetValue(c.Id, out var ss);
            ordersByCustomer.TryGetValue(c.Id, out var os);
            var salesCount = ss?.Count ?? 0;
            var totalSpent = ss?.Total ?? 0m;
            return new ServiceCustomerDto(
                c.Id, c.Name, c.DocumentType, c.DocumentNumber, c.Email, c.Phone, c.IsActive, c.CreatedAt,
                salesCount,
                os?.Count ?? 0,
                totalSpent,
                salesCount > 0 ? Math.Round(totalSpent / salesCount, 2) : 0m,
                ss?.LastDate);
        }).ToList();

        items = request.SortBy.ToLowerInvariant() switch
        {
            "spent" => items.OrderByDescending(c => c.TotalSpent).ToList(),
            "sales" => items.OrderByDescending(c => c.TotalSales).ToList(),
            "recent" => items.OrderByDescending(c => c.LastPurchaseAt).ToList(),
            _ => items
        };

        var paged = items
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        return new PagedResult<ServiceCustomerDto>(totalCount, request.Page, request.PageSize, paged);
    }
}
