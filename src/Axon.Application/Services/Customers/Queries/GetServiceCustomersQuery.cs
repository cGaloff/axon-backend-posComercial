using Axon.Application.Common.Models;
using MediatR;

namespace Axon.Application.Services.Customers.Queries;

public record GetServiceCustomersQuery(
    string? Search = null,
    bool IncludeInactive = false,
    string SortBy = "name",
    int Page = 1,
    int PageSize = 25)
    : IRequest<PagedResult<ServiceCustomerDto>>;
