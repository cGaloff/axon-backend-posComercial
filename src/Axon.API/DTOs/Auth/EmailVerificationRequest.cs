namespace Axon.API.DTOs.Auth;

public record RequestEmailVerificationRequest(string Purpose);

public record ConfirmEmailVerificationRequest(string Code);

public record ChangePasswordWithCodeRequest(string Code, string NewPassword);
