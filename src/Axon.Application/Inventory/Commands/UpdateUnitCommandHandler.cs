using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Inventory.Commands;

public class UpdateUnitCommandHandler : IRequestHandler<UpdateUnitCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateUnitCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<MediatRUnit> Handle(UpdateUnitCommand request, CancellationToken cancellationToken)
    {
        var unit = await _dbContext.Units.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken)
            ?? throw new DomainException("La unidad no existe.");

        var nameInUse = await _dbContext.Units.AnyAsync(
            u => u.Id != request.Id && EF.Functions.ILike(u.Name, request.Name), cancellationToken);

        if (nameInUse)
        {
            throw new DomainException($"Ya existe otra unidad con el nombre '{request.Name}'");
        }

        unit.Update(request.Name, request.Abbreviation);
        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
