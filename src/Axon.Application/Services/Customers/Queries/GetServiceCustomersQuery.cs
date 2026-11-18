using MediatR;

namespace Axon.Application.Services.Customers.Queries;

public record GetServiceCustomersQuery(string? Search = null, bool IncludeInactive = false)
    : IRequest<List<ServiceCustomerDto>>;
