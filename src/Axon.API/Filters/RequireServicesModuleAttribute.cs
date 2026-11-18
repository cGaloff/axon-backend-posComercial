using Axon.API.Common;
using Axon.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Axon.API.Filters;

// Bloquea los endpoints del módulo de servicios cuando el negocio no lo tiene
// activado (tenant_config.services_enabled = false). Responde 403 con code
// FORBIDDEN, igual que una falta de permiso, para que el frontend muestre el
// mensaje y NO redirija a la pantalla de cuenta bloqueada.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequireServicesModuleAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var tenantConfigRepository = context.HttpContext.RequestServices.GetRequiredService<ITenantConfigRepository>();

        var config = await tenantConfigRepository.GetAsync();

        if (config is null || !config.ServicesEnabled)
        {
            context.Result = new ObjectResult(new ApiResponse<object>
            {
                Success = false,
                Message = "El módulo de servicios no está activo para este negocio.",
                Errors = new List<string> { "El módulo de servicios no está activo para este negocio." },
                Code = ApiResponse<object>.ForbiddenCode
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
