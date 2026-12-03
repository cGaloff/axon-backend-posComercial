using Axon.Application.Interfaces;
using Axon.Domain.Entities.Sales;
using Axon.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Customers.Queries;

public class GetServiceCustomerByIdQueryHandler
    : IRequestHandler<GetServiceCustomerByIdQuery, ServiceCustomerDetailDto>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceCustomerByIdQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceCustomerDetailDto> Handle(GetServiceCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var customer = await _dbContext.ServiceCustomers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Cliente no encontrado.");

        var orders = await _dbContext.ServiceOrders
            .AsNoTracking()
            .Where(o => o.CustomerId == request.Id)
            .OrderByDescending(o => o.ReceivedAt)
            .Select(o => new ServiceCustomerOrderSummaryDto(
                o.Id, o.OrderNumber, o.Status.ToString(), o.Total, o.ReceivedAt))
            .ToListAsync(cancellationToken);

        var sales = await _dbContext.Sales
            .AsNoTracking()
            .Where(s => s.CustomerId == request.Id)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new ServiceCustomerSaleSummaryDto(
                s.Id, s.SaleNumber, s.Status.ToString(), s.Total, s.CreatedAt))
            .ToListAsync(cancellationToken);

        var completedSales = sales.Where(s => s.Status == SaleStatus.Completed.ToString()).ToList();
        var totalSpent = completedSales.Sum(s => s.Total);
        var totalSalesCount = completedSales.Count;

        return new ServiceCustomerDetailDto(
            customer.Id, customer.Name, customer.DocumentType, customer.DocumentNumber, customer.Email,
            customer.Phone, customer.IsActive, customer.CreatedAt,
            totalSalesCount,
            orders.Count,
            totalSpent,
            totalSalesCount > 0 ? Math.Round(totalSpent / totalSalesCount, 2) : 0m,
            completedSales.Count > 0 ? completedSales.Max(s => s.CreatedAt) : null,
            orders, sales);
    }
}
