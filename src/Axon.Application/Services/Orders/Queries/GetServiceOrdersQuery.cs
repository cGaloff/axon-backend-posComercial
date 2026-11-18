using Axon.Application.Common.Models;
using Axon.Domain.Entities.Services;
using MediatR;

namespace Axon.Application.Services.Orders.Queries;

public record GetServiceOrdersQuery(
    ServiceOrderStatus? Status = null,
    Guid? AssignedUserId = null,
    Guid? CustomerId = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Q = null,
    bool Overdue = false,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<ServiceOrderListItemDto>>;
