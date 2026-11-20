using Axon.Application.Interfaces;
using Axon.Domain.Entities;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Users.Commands;

public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, Guid>
{
    private const string TechnicianRole = "Técnico";

    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;

    public CreateUserCommandHandler(
        IApplicationDbContext dbContext,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IEmailService emailService)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _emailService = emailService;
    }

    public async Task<Guid> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var emailInUse = await _dbContext.Users.AnyAsync(u => u.Email == request.Email, cancellationToken);

        if (emailInUse)
        {
            throw new DomainException("Ya existe un usuario con ese email");
        }

        var role = await _dbContext.Roles
            .SingleOrDefaultAsync(r => r.Id == request.RoleId, cancellationToken)
            ?? throw new DomainException("El rol especificado no existe");

        var isTechnician = role.Name == TechnicianRole;
        var passwordHash = _passwordHasher.Hash(request.Password);
        var user = User.Create(request.FullName, request.Email, passwordHash, request.RoleId,
            emailVerified: !isTechnician);

        _dbContext.Users.Add(user);

        if (isTechnician)
        {
            var rawCode = EmailVerificationCode.GenerateCode();
            var code = EmailVerificationCode.Create(
                user.Id,
                EmailVerificationCode.HashCode(rawCode),
                "email_verify",
                DateTime.UtcNow.AddMinutes(EmailVerificationCode.DefaultTtlMinutes));

            _dbContext.EmailVerificationCodes.Add(code);
            await _unitOfWork.CommitAsync(cancellationToken);
            await _emailService.SendEmailVerificationCodeAsync(user.Email, user.FullName, rawCode);
        }
        else
        {
            await _unitOfWork.CommitAsync(cancellationToken);
        }

        return user.Id;
    }
}
