using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CashRegisterEntity = Axon.Domain.Entities.CashRegister.CashRegister;

namespace Axon.Application.CashRegister.Commands;

public record CreateCashRegisterCommand(string Name, string Description) : IRequest<Guid>;

public class CreateCashRegisterCommandHandler : IRequestHandler<CreateCashRegisterCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public CreateCashRegisterCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(CreateCashRegisterCommand request, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.CashRegisters
            .AnyAsync(r => r.Name == request.Name && r.IsActive, cancellationToken);

        if (exists)
        {
            throw new DomainException("Ya existe una caja activa con ese nombre.");
        }

        var register = CashRegisterEntity.Create(request.Name, request.Description);

        _dbContext.CashRegisters.Add(register);
        await _unitOfWork.CommitAsync(cancellationToken);

        return register.Id;
    }
}
