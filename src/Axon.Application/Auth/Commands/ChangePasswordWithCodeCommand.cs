using Axon.Application.Interfaces;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Auth.Commands;

public record ChangePasswordWithCodeCommand(string Code, string NewPassword) : IRequest<MediatRUnit>;

public class ChangePasswordWithCodeCommandValidator : AbstractValidator<ChangePasswordWithCodeCommand>
{
    public ChangePasswordWithCodeCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Length(6);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(6);
    }
}

public class ChangePasswordWithCodeCommandHandler : IRequestHandler<ChangePasswordWithCodeCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserContext _currentUser;

    public ChangePasswordWithCodeCommandHandler(
        IApplicationDbContext dbContext,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
    }

    public async Task<MediatRUnit> Handle(ChangePasswordWithCodeCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == _currentUser.UserId && u.IsActive, cancellationToken)
            ?? throw new DomainException("Usuario no encontrado.");

        if (!user.IsEmailVerified)
            throw new DomainException("Debes verificar tu correo antes de cambiar la contraseña.");

        var verification = await _dbContext.EmailVerificationCodes
            .Where(c => c.UserId == user.Id && c.Purpose == "password_change" && c.ConsumedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un código de verificación activo. Solicita uno nuevo.");

        verification.Verify(request.Code);

        user.ChangePassword(_passwordHasher.Hash(request.NewPassword));

        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
