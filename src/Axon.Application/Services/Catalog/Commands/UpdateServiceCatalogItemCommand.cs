using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Catalog.Commands;

public record UpdateServiceCatalogItemCommand(
    Guid Id,
    string Name,
    decimal DefaultPrice,
    decimal TaxRate,
    string? Description,
    string? Category) : IRequest<Unit>;

public class UpdateServiceCatalogItemCommandValidator : AbstractValidator<UpdateServiceCatalogItemCommand>
{
    public UpdateServiceCatalogItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DefaultPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxRate).GreaterThanOrEqualTo(0);
    }
}

public class UpdateServiceCatalogItemCommandHandler : IRequestHandler<UpdateServiceCatalogItemCommand, Unit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateServiceCatalogItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(UpdateServiceCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = await _dbContext.ServiceCatalogItems
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new DomainException("Ítem de catálogo no encontrado.");

        item.Update(request.Name, request.DefaultPrice, request.TaxRate, request.Description, request.Category);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
