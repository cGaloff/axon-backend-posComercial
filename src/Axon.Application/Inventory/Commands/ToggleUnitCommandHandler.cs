using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Inventory.Commands;

public class ToggleUnitCommandHandler : IRequestHandler<ToggleUnitCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public ToggleUnitCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<MediatRUnit> Handle(ToggleUnitCommand request, CancellationToken cancellationToken)
    {
        var unit = await _dbContext.Units.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken)
            ?? throw new DomainException("La unidad no existe.");

        if (unit.IsActive)
        {
            var productsUsingUnit = await _dbContext.Products.AnyAsync(
                p => p.UnitId == unit.Id && p.IsActive, cancellationToken);

            if (productsUsingUnit)
            {
                throw new DomainException("No se puede desactivar una unidad que tiene productos activos asignados.");
            }

            unit.Deactivate();
        }
        else
        {
            unit.Reactivate();
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
