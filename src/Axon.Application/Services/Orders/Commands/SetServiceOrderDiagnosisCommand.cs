using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record SetServiceOrderDiagnosisCommand(Guid OrderId, string Diagnosis) : IRequest<Unit>;

public class SetServiceOrderDiagnosisCommandValidator : AbstractValidator<SetServiceOrderDiagnosisCommand>
{
    public SetServiceOrderDiagnosisCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Diagnosis).NotEmpty().WithMessage("El diagnóstico no puede estar vacío.");
    }
}

public class SetServiceOrderDiagnosisCommandHandler : IRequestHandler<SetServiceOrderDiagnosisCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public SetServiceOrderDiagnosisCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(SetServiceOrderDiagnosisCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.SetDiagnosis(request.Diagnosis);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
