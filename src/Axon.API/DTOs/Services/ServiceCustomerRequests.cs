namespace Axon.API.DTOs.Services;

public record CreateServiceCustomerRequest(
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone);

public record UpdateServiceCustomerRequest(
    string Name,
    string? DocumentNumber,
    string? Email,
    string? Phone);
