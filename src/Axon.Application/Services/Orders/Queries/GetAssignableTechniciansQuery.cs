using Axon.Application.Interfaces;
using Axon.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Queries;

public record TechnicianDto(Guid Id, string FullName);

// Técnicos asignables a una orden (usuarios activos con rol Técnico), para el
// selector de asignación sin depender del permiso users:read.
public record GetAssignableTechniciansQuery : IRequest<List<TechnicianDto>>;

public class GetAssignableTechniciansQueryHandler : IRequestHandler<GetAssignableTechniciansQuery, List<TechnicianDto>>
{
    private const string TechnicianRoleName = "Técnico";

    private readonly IApplicationDbContext _dbContext;

    public GetAssignableTechniciansQueryHandler(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<TechnicianDto>> Handle(GetAssignableTechniciansQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role != null && u.Role.Name == TechnicianRoleName)
            .OrderBy(u => u.FullName)
            .Select(u => new TechnicianDto(u.Id, u.FullName))
            .ToListAsync(cancellationToken);
    }
}
