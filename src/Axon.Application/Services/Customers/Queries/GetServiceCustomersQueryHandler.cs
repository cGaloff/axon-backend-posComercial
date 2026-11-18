using Axon.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Customers.Queries;

public class GetServiceCustomersQueryHandler : IRequestHandler<GetServiceCustomersQuery, List<ServiceCustomerDto>>
{
    private readonly IApplicationDbContext _dbContext;

    public GetServiceCustomersQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ServiceCustomerDto>> Handle(GetServiceCustomersQuery request, CancellationToken cancellationToken)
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

        return await query
            .OrderBy(c => c.Name)
            .Select(c => new ServiceCustomerDto(
                c.Id, c.Name, c.DocumentNumber, c.Email, c.Phone, c.IsActive, c.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
