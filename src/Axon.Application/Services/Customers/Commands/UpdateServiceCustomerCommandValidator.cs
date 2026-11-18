using FluentValidation;

namespace Axon.Application.Services.Customers.Commands;

public class UpdateServiceCustomerCommandValidator : AbstractValidator<UpdateServiceCustomerCommand>
{
    public UpdateServiceCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del cliente es obligatorio.")
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("El correo no tiene un formato válido.")
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.DocumentNumber).MaximumLength(30);
        RuleFor(x => x.Phone).MaximumLength(50);
    }
}
