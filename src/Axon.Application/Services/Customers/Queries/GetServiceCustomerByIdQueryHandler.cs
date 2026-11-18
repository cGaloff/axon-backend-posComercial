using Axon.Application.Interfaces;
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

        return new ServiceCustomerDetailDto(
            customer.Id, customer.Name, customer.DocumentNumber, customer.Email,
            customer.Phone, customer.IsActive, customer.CreatedAt, orders);
    }
}
