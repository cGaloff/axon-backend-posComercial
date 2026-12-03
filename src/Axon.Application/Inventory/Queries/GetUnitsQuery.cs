using MediatR;

namespace Axon.Application.Inventory.Queries;

public record GetUnitsQuery(bool IncludeInactive = false) : IRequest<List<UnitDto>>;

public record UnitDto(Guid Id, string Name, string Abbreviation, bool IsActive);
