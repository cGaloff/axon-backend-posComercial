using MediatR;

namespace Axon.Application.Services.Customers.Queries;

public record GetServiceCustomerByIdQuery(Guid Id) : IRequest<ServiceCustomerDetailDto>;
