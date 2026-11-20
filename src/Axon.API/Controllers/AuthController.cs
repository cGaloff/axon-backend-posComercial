using Axon.API.Common;
using Axon.API.DTOs.Auth;
using Axon.Application.Auth.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        // Detrás de Nginx con ForwardedHeaders ya configurado (ver Program.cs),
        // RemoteIpAddress ya refleja la IP real del cliente, no la del proxy.
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();

        var command = new LoginCommand(request.Email, request.Password, request.TenantSlug, ipAddress);
        var result = await _mediator.Send(command);

        return Ok(ApiResponse<LoginResult>.Ok(result, "Login exitoso"));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshTokenRequest request)
    {
        var result = await _mediator.Send(new RefreshTokenCommand(request.RefreshToken));

        return Ok(ApiResponse<LoginResult>.Ok(result, "Token renovado"));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(RefreshTokenRequest request)
    {
        await _mediator.Send(new LogoutCommand(request.RefreshToken));

        return Ok(ApiResponse<string>.Ok("ok", "Sesión cerrada"));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        await _mediator.Send(new ForgotPasswordCommand(request.Email, request.TenantSlug));

        // Mensaje siempre igual, exista o no el email: distinguirlo permitiría
        // usar este endpoint para enumerar correos registrados.
        return Ok(ApiResponse<string>.Ok("ok", "Si el correo existe, se envió un enlace de recuperación."));
    }

    // Auto-servicio (sin RequirePermission adicional, solo estar autenticado):
    // cada usuario cambia SU contraseña, la misma para portal web y POS.
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        await _mediator.Send(new ChangeOwnPasswordCommand(request.CurrentPassword, request.NewPassword));

        return Ok(ApiResponse<string>.Ok(
            "ok", "Contraseña actualizada exitosamente tanto para el portal web como para el sistema POS."));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        await _mediator.Send(new ResetPasswordCommand(request.Token, request.NewPassword, request.TenantSlug));

        return Ok(ApiResponse<string>.Ok("ok", "Contraseña actualizada"));
    }

    [HttpPost("request-email-verification")]
    [Authorize]
    public async Task<IActionResult> RequestEmailVerification(DTOs.Auth.RequestEmailVerificationRequest request)
    {
        await _mediator.Send(new RequestEmailVerificationCommand(request.Purpose));

        return Ok(ApiResponse<string>.Ok("ok", "Código de verificación enviado al correo."));
    }

    [HttpPost("confirm-email-verification")]
    [Authorize]
    public async Task<IActionResult> ConfirmEmailVerification(DTOs.Auth.ConfirmEmailVerificationRequest request)
    {
        await _mediator.Send(new ConfirmEmailVerificationCommand(request.Code));

        return Ok(ApiResponse<string>.Ok("ok", "Correo verificado exitosamente."));
    }

    [HttpPost("change-password-with-code")]
    [Authorize]
    public async Task<IActionResult> ChangePasswordWithCode(DTOs.Auth.ChangePasswordWithCodeRequest request)
    {
        await _mediator.Send(new ChangePasswordWithCodeCommand(request.Code, request.NewPassword));

        return Ok(ApiResponse<string>.Ok("ok", "Contraseña actualizada exitosamente."));
    }
}
