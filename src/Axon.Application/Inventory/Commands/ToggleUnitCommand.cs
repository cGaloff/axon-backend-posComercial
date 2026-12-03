using MediatR;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Inventory.Commands;

public record ToggleUnitCommand(Guid Id) : IRequest<MediatRUnit>;
