using MediatR;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Customers.Commands;

public record UpdateServiceCustomerCommand(
    Guid Id,
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone) : IRequest<Unit>;
