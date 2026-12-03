using Axon.Domain.Entities.Sales;

namespace Axon.API.DTOs.Services;

public record CreateServiceCustomerRequest(
    string Name,
    CustomerDocumentType? DocumentType,
    string? DocumentNumber,
    string? Email,
    string? Phone);

public record UpdateServiceCustomerRequest(
    string Name,
    CustomerDocumentType? DocumentType,
    string? DocumentNumber,
    string? Email,
    string? Phone);
