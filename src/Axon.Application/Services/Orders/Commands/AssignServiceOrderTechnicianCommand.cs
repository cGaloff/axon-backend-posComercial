using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record AssignServiceOrderTechnicianCommand(Guid OrderId, Guid AssignedUserId) : IRequest<Unit>;

public class AssignServiceOrderTechnicianCommandValidator : AbstractValidator<AssignServiceOrderTechnicianCommand>
{
    public AssignServiceOrderTechnicianCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.AssignedUserId).NotEmpty();
    }
}

public class AssignServiceOrderTechnicianCommandHandler : IRequestHandler<AssignServiceOrderTechnicianCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public AssignServiceOrderTechnicianCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(AssignServiceOrderTechnicianCommand request, CancellationToken cancellationToken)
    {
        var userExists = await _dbContext.Users
            .AnyAsync(u => u.Id == request.AssignedUserId, cancellationToken);

        if (!userExists)
        {
            throw new DomainException("El usuario asignado no existe.");
        }

        var order = await _dbContext.ServiceOrders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.AssignTechnician(request.AssignedUserId);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
