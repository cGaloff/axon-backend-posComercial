using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.CashRegister.Commands;

public record UpdateCashRegisterCommand(Guid Id, string Name, string Description) : IRequest<MediatRUnit>;

public class UpdateCashRegisterCommandHandler : IRequestHandler<UpdateCashRegisterCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateCashRegisterCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<MediatRUnit> Handle(UpdateCashRegisterCommand request, CancellationToken cancellationToken)
    {
        var register = await _dbContext.CashRegisters
            .SingleOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Caja no encontrada.");

        var nameConflict = await _dbContext.CashRegisters
            .AnyAsync(r => r.Id != request.Id && r.Name == request.Name && r.IsActive, cancellationToken);

        if (nameConflict)
        {
            throw new DomainException("Ya existe otra caja activa con ese nombre.");
        }

        register.Update(request.Name, request.Description);
        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
