using System.Globalization;
using System.Text;
using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Commands;

public record AddServiceOrderInspectionPointCommand(Guid OrderId, string Label) : IRequest<string>;

public class AddServiceOrderInspectionPointCommandValidator : AbstractValidator<AddServiceOrderInspectionPointCommand>
{
    public AddServiceOrderInspectionPointCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Label).NotEmpty().WithMessage("La etiqueta del punto es obligatoria.").MaximumLength(100);
    }
}

public class AddServiceOrderInspectionPointCommandHandler : IRequestHandler<AddServiceOrderInspectionPointCommand, string>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public AddServiceOrderInspectionPointCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<string> Handle(AddServiceOrderInspectionPointCommand request, CancellationToken cancellationToken)
    {
        var order = await _dbContext.ServiceOrders
            .Include(o => o.InspectionPoints)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        var existingKeys = order.InspectionPoints.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var key = UniqueKey(Slugify(request.Label), existingKeys);

        order.AddInspectionPoint(key, request.Label.Trim());
        await _unitOfWork.CommitAsync(cancellationToken);

        return key;
    }

    private static string Slugify(string label)
    {
        // Quita acentos para que la clave sea ASCII ("botón" -> "boton").
        var normalized = label.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
            else if (c is ' ' or '-' or '_' && sb.Length > 0 && sb[^1] != '_')
            {
                sb.Append('_');
            }
        }

        var slug = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(slug) ? "punto" : slug;
    }

    private static string UniqueKey(string baseKey, HashSet<string> existing)
    {
        if (!existing.Contains(baseKey))
        {
            return baseKey;
        }

        var i = 2;
        while (existing.Contains($"{baseKey}_{i}"))
        {
            i++;
        }

        return $"{baseKey}_{i}";
    }
}
