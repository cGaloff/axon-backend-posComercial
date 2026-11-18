using MediatR;

namespace Axon.Application.Services.Orders.Queries;

public record GetServiceOrderByIdQuery(Guid Id) : IRequest<ServiceOrderDetailDto>;
