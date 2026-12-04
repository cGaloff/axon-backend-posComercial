using Axon.API.Common;
using Axon.Application.Common.Models;
using Axon.Application.Platform.Commands;
using Axon.Application.Platform.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Axon.API.Controllers;

[ApiController]
[Route("api/platform")]
public class PlatformAdminController : ControllerBase
{
    private const string PlatformSecretHeader = "X-Platform-Secret";

    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;

    public PlatformAdminController(IMediator mediator, IConfiguration configuration)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    [HttpGet("tenants")]
    public async Task<IActionResult> GetAllTenants(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] bool? isTrial,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (!HasValidSecret()) return Unauthorized();

        var result = await _mediator.Send(new GetAllTenantsQuery(search, status, isTrial, page, pageSize));

        return Ok(ApiResponse<PagedResult<PlatformTenantDto>>.Ok(result));
    }

    [HttpGet("tenants/{slug}")]
    public async Task<IActionResult> GetTenantDetail(string slug)
    {
        if (!HasValidSecret()) return Unauthorized();

        var result = await _mediator.Send(new GetTenantDetailQuery(slug));

        if (result is null)
            return NotFound(ApiResponse<object>.Fail("Tenant no encontrado"));

        return Ok(ApiResponse<TenantDetailDto>.Ok(result));
    }

    [HttpPatch("tenants/{slug}/toggle")]
    public async Task<IActionResult> ToggleTenant(string slug, [FromBody] ToggleTenantRequest request)
    {
        if (!HasValidSecret()) return Unauthorized();

        var result = await _mediator.Send(new ToggleTenantCommand(slug, request.Active));

        var message = result.IsActive ? "Tenant activado" : "Tenant suspendido";
        return Ok(ApiResponse<ToggleTenantResult>.Ok(result, message));
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard()
    {
        if (!HasValidSecret()) return Unauthorized();

        var result = await _mediator.Send(new GetPlatformDashboardQuery());

        return Ok(ApiResponse<PlatformDashboardDto>.Ok(result));
    }

    private bool HasValidSecret()
    {
        var expectedSecret = _configuration["Platform:Secret"]
            ?? _configuration["Provisioning:Secret"];

        return !string.IsNullOrEmpty(expectedSecret) &&
               Request.Headers.TryGetValue(PlatformSecretHeader, out var providedSecret) &&
               providedSecret == expectedSecret;
    }
}

public record ToggleTenantRequest(bool Active);
