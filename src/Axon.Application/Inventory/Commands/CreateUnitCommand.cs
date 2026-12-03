using MediatR;

namespace Axon.Application.Inventory.Commands;

public record CreateUnitCommand(string Name, string Abbreviation) : IRequest<Guid>;
