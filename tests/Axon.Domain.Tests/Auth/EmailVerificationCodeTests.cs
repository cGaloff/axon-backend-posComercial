using Axon.Domain.Entities;
using Axon.Domain.Exceptions;

namespace Axon.Domain.Tests.Auth;

public class EmailVerificationCodeTests
{
    [Fact]
    public void Verify_CodigoCorrecto_MarcaConsumed()
    {
        var rawCode = EmailVerificationCode.GenerateCode();
        var code = EmailVerificationCode.Create(
            Guid.NewGuid(), EmailVerificationCode.HashCode(rawCode), "email_verify",
            DateTime.UtcNow.AddMinutes(5));

        code.Verify(rawCode);

        Assert.NotNull(code.ConsumedAt);
        Assert.False(code.IsActive);
    }

    [Fact]
    public void Verify_CodigoIncorrecto_IncrementaIntentos()
    {
        var code = EmailVerificationCode.Create(
            Guid.NewGuid(), EmailVerificationCode.HashCode("123456"), "email_verify",
            DateTime.UtcNow.AddMinutes(5));

        Assert.Throws<DomainException>(() => code.Verify("999999"));
        Assert.Equal(1, code.FailedAttempts);
        Assert.True(code.IsActive);
    }

    [Fact]
    public void Verify_MaxIntentos_Bloquea()
    {
        var code = EmailVerificationCode.Create(
            Guid.NewGuid(), EmailVerificationCode.HashCode("123456"), "email_verify",
            DateTime.UtcNow.AddMinutes(5));

        for (int i = 0; i < EmailVerificationCode.MaxAttempts; i++)
        {
            Assert.Throws<DomainException>(() => code.Verify("999999"));
        }

        Assert.False(code.IsActive);
        Assert.NotNull(code.ConsumedAt);
    }

    [Fact]
    public void Verify_CodigoExpirado_Lanza()
    {
        var code = EmailVerificationCode.Create(
            Guid.NewGuid(), EmailVerificationCode.HashCode("123456"), "email_verify",
            DateTime.UtcNow.AddMinutes(-1));

        Assert.Throws<DomainException>(() => code.Verify("123456"));
    }

    [Fact]
    public void Verify_YaConsumido_Lanza()
    {
        var rawCode = "123456";
        var code = EmailVerificationCode.Create(
            Guid.NewGuid(), EmailVerificationCode.HashCode(rawCode), "email_verify",
            DateTime.UtcNow.AddMinutes(5));

        code.Verify(rawCode);
        Assert.Throws<DomainException>(() => code.Verify(rawCode));
    }

    [Fact]
    public void GenerateCode_Tiene6Digitos()
    {
        var code = EmailVerificationCode.GenerateCode();
        Assert.Equal(6, code.Length);
        Assert.True(int.TryParse(code, out _));
    }

    [Fact]
    public void User_VerifyEmail_MarcaVerificado()
    {
        var user = User.Create("Test", "test@test.com", "hash", Guid.NewGuid(), emailVerified: false);
        Assert.False(user.IsEmailVerified);

        user.VerifyEmail();
        Assert.True(user.IsEmailVerified);
    }

    [Fact]
    public void User_CreateSinEmailVerified_DefaultFalse()
    {
        var user = User.Create("Test", "test@test.com", "hash", Guid.NewGuid());
        Assert.False(user.IsEmailVerified);
    }

    [Fact]
    public void User_CreateConEmailVerified_True()
    {
        var user = User.Create("Test", "test@test.com", "hash", Guid.NewGuid(), emailVerified: true);
        Assert.True(user.IsEmailVerified);
    }
}
