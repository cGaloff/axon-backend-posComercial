using MediatR;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Inventory.Commands;

public record UpdateUnitCommand(Guid Id, string Name, string Abbreviation) : IRequest<MediatRUnit>;
