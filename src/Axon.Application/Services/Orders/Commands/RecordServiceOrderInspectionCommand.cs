using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record InspectionPointInput(string Key, InspectionResult Result, string? Observation);

public record RecordServiceOrderInspectionCommand(
    Guid OrderId,
    string Phase,
    IReadOnlyList<InspectionPointInput> Points) : IRequest<Unit>;

public class RecordServiceOrderInspectionCommandValidator : AbstractValidator<RecordServiceOrderInspectionCommand>
{
    public const string PhaseIngreso = "ingreso";
    public const string PhaseEntrega = "entrega";

    public RecordServiceOrderInspectionCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();

        RuleFor(x => x.Phase)
            .Must(p => string.Equals(p, PhaseIngreso, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(p, PhaseEntrega, StringComparison.OrdinalIgnoreCase))
            .WithMessage("La fase debe ser 'ingreso' o 'entrega'.");

        RuleFor(x => x.Points).NotEmpty().WithMessage("Debe enviar al menos un punto de inspección.");
    }
}

public class RecordServiceOrderInspectionCommandHandler : IRequestHandler<RecordServiceOrderInspectionCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public RecordServiceOrderInspectionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(RecordServiceOrderInspectionCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.InspectionPoints)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var isIngreso = string.Equals(
            request.Phase, RecordServiceOrderInspectionCommandValidator.PhaseIngreso, StringComparison.OrdinalIgnoreCase);

        foreach (var point in request.Points)
        {
            if (isIngreso)
            {
                order.RecordInspectionIngreso(point.Key, point.Result, point.Observation);
            }
            else
            {
                order.RecordInspectionEntrega(point.Key, point.Result, point.Observation);
            }
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
