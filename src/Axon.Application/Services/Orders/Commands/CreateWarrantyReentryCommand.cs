using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Commands;

public record CreateWarrantyReentryCommand(Guid OriginalOrderId, string ReportedProblem) : IRequest<Guid>;

public class CreateWarrantyReentryCommandValidator : AbstractValidator<CreateWarrantyReentryCommand>
{
    public CreateWarrantyReentryCommandValidator()
    {
        RuleFor(x => x.OriginalOrderId).NotEmpty();
        RuleFor(x => x.ReportedProblem).NotEmpty().WithMessage("El problema reportado es obligatorio.");
    }
}

public class CreateWarrantyReentryCommandHandler : IRequestHandler<CreateWarrantyReentryCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public CreateWarrantyReentryCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Guid> Handle(CreateWarrantyReentryCommand request, CancellationToken cancellationToken)
    {
        var original = await _dbContext.ServiceOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.OriginalOrderId, cancellationToken)
            ?? throw new DomainException("Orden original no encontrada.");

        var sequenceNumber = await _dbContext.GetNextServiceOrderNumberAsync(cancellationToken);

        var reentry = ServiceOrder.CreateWarrantyReentry(
            original, sequenceNumber, _currentUser.UserId, request.ReportedProblem);

        _dbContext.ServiceOrders.Add(reentry);
        await _unitOfWork.CommitAsync(cancellationToken);

        return reentry.Id;
    }
}
