using MediatR;

namespace Axon.Application.Platform.Commands;

public record ToggleTenantCommand(string Slug, bool Active) : IRequest<ToggleTenantResult>;

public record ToggleTenantResult(string Slug, bool IsActive);
