using Axon.Application.Interfaces;
using Axon.Domain.Entities.CashRegister;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.CashRegister.Commands;

public record ToggleCashRegisterCommand(Guid Id, bool Active) : IRequest<MediatRUnit>;

public class ToggleCashRegisterCommandHandler : IRequestHandler<ToggleCashRegisterCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public ToggleCashRegisterCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<MediatRUnit> Handle(ToggleCashRegisterCommand request, CancellationToken cancellationToken)
    {
        var register = await _dbContext.CashRegisters
            .SingleOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Caja no encontrada.");

        if (!request.Active)
        {
            var hasOpenSession = await _dbContext.CashSessions
                .AnyAsync(s => s.CashRegisterId == request.Id && s.Status == CashSessionStatus.Open, cancellationToken);

            if (hasOpenSession)
            {
                throw new DomainException("No se puede desactivar una caja con sesión abierta. Ciérrela primero.");
            }

            register.Deactivate();
        }
        else
        {
            register.Activate();
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
