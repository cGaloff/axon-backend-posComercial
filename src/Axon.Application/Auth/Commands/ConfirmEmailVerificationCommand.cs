using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Auth.Commands;

public record ConfirmEmailVerificationCommand(string Code) : IRequest<MediatRUnit>;

public class ConfirmEmailVerificationCommandValidator : AbstractValidator<ConfirmEmailVerificationCommand>
{
    public ConfirmEmailVerificationCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Length(6);
    }
}

public class ConfirmEmailVerificationCommandHandler : IRequestHandler<ConfirmEmailVerificationCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public ConfirmEmailVerificationCommandHandler(
        IApplicationDbContext dbContext,
        IUnitOfWork unitOfWork,
        ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<MediatRUnit> Handle(ConfirmEmailVerificationCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == _currentUser.UserId && u.IsActive, cancellationToken)
            ?? throw new DomainException("Usuario no encontrado.");

        if (user.IsEmailVerified)
            throw new DomainException("El correo ya está verificado.");

        var verification = await _dbContext.EmailVerificationCodes
            .Where(c => c.UserId == user.Id && c.Purpose == "email_verify" && c.ConsumedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un código de verificación activo. Solicita uno nuevo.");

        verification.Verify(request.Code);

        user.VerifyEmail();

        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
