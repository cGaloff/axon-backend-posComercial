using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Catalog.Commands;

public record ToggleServiceCatalogItemCommand(Guid Id, bool IsActive) : IRequest<Unit>;

public class ToggleServiceCatalogItemCommandValidator : AbstractValidator<ToggleServiceCatalogItemCommand>
{
    public ToggleServiceCatalogItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public class ToggleServiceCatalogItemCommandHandler : IRequestHandler<ToggleServiceCatalogItemCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public ToggleServiceCatalogItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(ToggleServiceCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = await _dbContext.ServiceCatalogItems
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Ítem de catálogo no encontrado.");

        if (request.IsActive) item.Activate();
        else item.Deactivate();

        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
