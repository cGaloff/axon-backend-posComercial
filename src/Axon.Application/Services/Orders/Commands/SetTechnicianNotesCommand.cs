using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record SetTechnicianNotesCommand(Guid OrderId, string? TechnicianNotes) : IRequest<Unit>;

public class SetTechnicianNotesCommandValidator : AbstractValidator<SetTechnicianNotesCommand>
{
    public SetTechnicianNotesCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}

public class SetTechnicianNotesCommandHandler : IRequestHandler<SetTechnicianNotesCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public SetTechnicianNotesCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(SetTechnicianNotesCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.SetTechnicianNotes(request.TechnicianNotes);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
