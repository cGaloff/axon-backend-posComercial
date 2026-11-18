using Axon.Domain.Entities.Services;

namespace Axon.API.DTOs.Services;

public record TransitionRequest(ServiceOrderStatus ToStatus, string? Note);
