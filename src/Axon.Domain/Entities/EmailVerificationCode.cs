using System.Security.Cryptography;
using System.Text;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Entities;

public class EmailVerificationCode
{
    public const int MaxAttempts = 5;
    public const int CodeLength = 6;
    public const int DefaultTtlMinutes = 5;

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string CodeHash { get; private set; } = string.Empty;
    public string Purpose { get; private set; } = string.Empty;
    public int FailedAttempts { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ConsumedAt { get; private set; }

    public bool IsActive => ConsumedAt is null && ExpiresAt > DateTime.UtcNow && FailedAttempts < MaxAttempts;

    private EmailVerificationCode() { }

    public static EmailVerificationCode Create(Guid userId, string codeHash, string purpose, DateTime expiresAt)
    {
        return new EmailVerificationCode
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CodeHash = codeHash,
            Purpose = purpose,
            ExpiresAt = expiresAt,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Verify(string rawCode)
    {
        if (ConsumedAt is not null)
            throw new DomainException("Este código ya fue utilizado.");

        if (ExpiresAt <= DateTime.UtcNow)
            throw new DomainException("El código ha expirado.");

        if (FailedAttempts >= MaxAttempts)
            throw new DomainException("Se superó el límite de intentos.");

        if (HashCode(rawCode) != CodeHash)
        {
            FailedAttempts++;
            if (FailedAttempts >= MaxAttempts)
                ConsumedAt = DateTime.UtcNow;

            throw new DomainException("Código incorrecto.");
        }

        ConsumedAt = DateTime.UtcNow;
    }

    public void MarkConsumed()
    {
        ConsumedAt = DateTime.UtcNow;
    }

    public static string GenerateCode()
    {
        return RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
    }

    public static string HashCode(string rawCode)
    {
        var bytes = Encoding.UTF8.GetBytes(rawCode);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }
}
