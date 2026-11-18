using MediatR;

namespace Axon.Application.Services.Customers.Commands;

public record CreateServiceCustomerCommand(
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone) : IRequest<Guid>;
