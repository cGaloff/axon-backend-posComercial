using Axon.Domain.Entities.Sales;
using MediatR;

namespace Axon.Application.Services.Customers.Commands;

public record CreateServiceCustomerCommand(
    string Name,
    CustomerDocumentType? DocumentType,
    string? DocumentNumber,
    string? Email,
    string? Phone) : IRequest<Guid>;
