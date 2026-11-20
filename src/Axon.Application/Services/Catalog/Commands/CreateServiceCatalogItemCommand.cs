using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Axon.Application.Services.Catalog.Commands;

public record CreateServiceCatalogItemCommand(
    string Name,
    decimal DefaultPrice,
    decimal TaxRate,
    string? Description,
    string? Category) : IRequest<Guid>;

public class CreateServiceCatalogItemCommandValidator : AbstractValidator<CreateServiceCatalogItemCommand>
{
    public CreateServiceCatalogItemCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DefaultPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxRate).GreaterThanOrEqualTo(0);
    }
}

public class CreateServiceCatalogItemCommandHandler : IRequestHandler<CreateServiceCatalogItemCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public CreateServiceCatalogItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<Guid> Handle(CreateServiceCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = ServiceCatalogItem.Create(request.Name, request.DefaultPrice, request.TaxRate, request.Description, request.Category);

        _dbContext.ServiceCatalogItems.Add(item);
        await _unitOfWork.CommitAsync(cancellationToken);

        return item.Id;
    }
}
