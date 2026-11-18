using FluentValidation;

namespace Axon.Application.Services.Orders.Commands;

public class CreateServiceOrderCommandValidator : AbstractValidator<CreateServiceOrderCommand>
{
    public CreateServiceOrderCommandValidator()
    {
        RuleFor(x => x.ReportedProblem)
            .NotEmpty().WithMessage("El problema reportado es obligatorio.")
            .MaximumLength(2000);

        // Si no se elige un cliente del directorio, hay que dar al menos su nombre.
        RuleFor(x => x.CustomerName)
            .NotEmpty().WithMessage("El nombre del cliente es obligatorio.")
            .When(x => x.CustomerId is null);

        RuleFor(x => x.CustomerEmail)
            .EmailAddress().WithMessage("El correo del cliente no tiene un formato válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.CustomerEmail));
    }
}
