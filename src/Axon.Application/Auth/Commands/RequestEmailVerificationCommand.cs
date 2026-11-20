using Axon.Application.Interfaces;
using Axon.Domain.Entities;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.Auth.Commands;

public record RequestEmailVerificationCommand(string Purpose) : IRequest<MediatRUnit>;

public class RequestEmailVerificationCommandValidator : AbstractValidator<RequestEmailVerificationCommand>
{
    public RequestEmailVerificationCommandValidator()
    {
        RuleFor(x => x.Purpose).NotEmpty().Must(p => p is "email_verify" or "password_change");
    }
}

public class RequestEmailVerificationCommandHandler : IRequestHandler<RequestEmailVerificationCommand, MediatRUnit>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailService _emailService;
    private readonly ICurrentUserContext _currentUser;

    public RequestEmailVerificationCommandHandler(
        IApplicationDbContext dbContext,
        IUnitOfWork unitOfWork,
        IEmailService emailService,
        ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _emailService = emailService;
        _currentUser = currentUser;
    }

    public async Task<MediatRUnit> Handle(RequestEmailVerificationCommand request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == _currentUser.UserId && u.IsActive, cancellationToken)
            ?? throw new DomainException("Usuario no encontrado.");

        if (request.Purpose == "email_verify" && user.IsEmailVerified)
            throw new DomainException("El correo ya está verificado.");

        if (request.Purpose == "password_change" && !user.IsEmailVerified)
            throw new DomainException("Debes verificar tu correo antes de cambiar la contraseña.");

        var activeCodes = await _dbContext.EmailVerificationCodes
            .Where(c => c.UserId == user.Id && c.Purpose == request.Purpose && c.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var old in activeCodes)
            old.MarkConsumed();

        var rawCode = EmailVerificationCode.GenerateCode();
        var code = EmailVerificationCode.Create(
            user.Id,
            EmailVerificationCode.HashCode(rawCode),
            request.Purpose,
            DateTime.UtcNow.AddMinutes(EmailVerificationCode.DefaultTtlMinutes));

        _dbContext.EmailVerificationCodes.Add(code);
        await _unitOfWork.CommitAsync(cancellationToken);

        await _emailService.SendEmailVerificationCodeAsync(user.Email, user.FullName, rawCode);

        return MediatRUnit.Value;
    }
}
