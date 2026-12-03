using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using InventoryUnit = Axon.Domain.Entities.Inventory.Unit;

namespace Axon.Application.Inventory.Commands;

public class CreateUnitCommandHandler : IRequestHandler<CreateUnitCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public CreateUnitCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(CreateUnitCommand request, CancellationToken cancellationToken)
    {
        var nameInUse = await _dbContext.Units.AnyAsync(
            u => EF.Functions.ILike(u.Name, request.Name), cancellationToken);

        if (nameInUse)
        {
            throw new DomainException($"Ya existe una unidad con el nombre '{request.Name}'");
        }

        var unit = InventoryUnit.Create(request.Name, request.Abbreviation);

        _dbContext.Units.Add(unit);
        await _unitOfWork.CommitAsync(cancellationToken);

        return unit.Id;
    }
}
