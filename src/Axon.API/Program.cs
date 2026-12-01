using System.Text;
using System.Text.Json.Serialization;
using Axon.API.Middleware;
using Axon.Application.Auth.Commands;
using Axon.Application.Common.Behaviors;
using Axon.Application.Interfaces;
using Axon.Application.Services.Alerts;
using Axon.Application.Tenants.Services;
using Axon.Domain.Interfaces;
using Axon.Infrastructure.BackgroundServices;
using Axon.Infrastructure.MultiTenant;
using Axon.Infrastructure.Persistence;
using Axon.Infrastructure.Persistence.Repositories;
using Axon.Infrastructure.Security;
using Axon.Infrastructure.Services;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters
            .Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        // ASP.NET devuelve ProblemDetails por defecto en 400 de model binding.
        // Unificamos al envelope ApiResponse para que el cliente siempre vea
        // { success, message, data, errors: string[] } igual que FluentValidation.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .SelectMany(kvp => kvp.Value!.Errors
                    .Select(e => string.IsNullOrEmpty(e.ErrorMessage)
                        ? e.Exception?.Message ?? "Error de validación"
                        : e.ErrorMessage))
                .ToList();

            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(
                Axon.API.Common.ApiResponse<object>.Fail(errors));
        };
    });

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Autorización JWT. Ingresa: Bearer {token}"
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document),
            new List<string>()
        }
    });
});

builder.Services.AddMemoryCache();

const string FrontendCorsPolicy = "FrontendCorsPolicy";

// En prod llega como un único texto separado por comas (CORS_ALLOWED_ORIGINS
// → Cors__AllowedOrigins). Get<string[]>() ignora ese valor y se quedaba solo
// con el array de appsettings.json, así que el texto tiene prioridad si viene.
var corsSection = builder.Configuration.GetSection("Cors:AllowedOrigins");
var allowedOrigins = (!string.IsNullOrWhiteSpace(corsSection.Value)
        ? corsSection.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        : corsSection.Get<string[]>())
    ?? throw new InvalidOperationException("La sección 'Cors:AllowedOrigins' no está configurada.");

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        // Sin AllowCredentials: el frontend manda el JWT en el header Authorization,
        // no en cookies, así que no hace falta habilitar el modo de credenciales de CORS.
        // "*" como origen único → AllowAnyOrigin (WithOrigins("*") no funciona en ASP.NET).
        if (allowedOrigins is ["*"])
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        else
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});

var masterConnectionString = builder.Configuration.GetConnectionString("MasterDb")
    ?? throw new InvalidOperationException("La cadena de conexión 'MasterDb' no está configurada.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(masterConnectionString));
builder.Services.AddScoped<IMasterDbContext>(sp => sp.GetRequiredService<AppDbContext>());

// TenantDbContext se conecta a la misma base física (multi-tenant por schema);
// el cambio de schema por request lo hace TenantSchemaInterceptor, ya registrado
// dentro de TenantDbContext.OnConfiguring a partir del ITenantContext inyectado.
builder.Services.AddDbContext<TenantDbContext>(options => options.UseNpgsql(masterConnectionString));
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<TenantDbContext>());

// Se registra el tipo concreto porque TenantResolutionMiddleware necesita
// llamar TenantContext.SetTenant(), que no forma parte de ITenantContext.
// ITenantContext se mapea a la misma instancia por scope para el resto del código.
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

builder.Services.AddScoped<TenantResolver>();
builder.Services.AddScoped<ITenantCacheInvalidator>(sp => sp.GetRequiredService<TenantResolver>());
builder.Services.AddScoped<TenantSchemaInitializer>();
builder.Services.AddScoped<ITenantSchemaInitializer>(sp => sp.GetRequiredService<TenantSchemaInitializer>());
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Security
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserContext, CurrentUserContext>();

// Sales
builder.Services.AddScoped<IPdfService, PdfService>();
builder.Services.AddScoped<IEmailService, EmailService>();

// WhatsApp
builder.Services.AddHttpClient<IWhatsAppService, WhatsAppService>();

// Inventory
builder.Services.AddScoped<IBarcodeService, BarcodeService>();

// Cash Register
builder.Services.AddScoped<ICashSessionRepository, CashSessionRepository>();

// Configuración del tenant
builder.Services.AddScoped<ITenantConfigRepository, TenantConfigRepository>();

// Suscripciones / vencimiento de prueba gratuita
builder.Services.AddScoped<ISubscriptionExpirationSweeper, SubscriptionExpirationSweeper>();
builder.Services.AddHostedService<SubscriptionExpirationBackgroundService>();

// SLA: alertas de órdenes de servicio vencidas
builder.Services.AddScoped<IServiceOrderOverdueSweeper, ServiceOrderOverdueSweeper>();
builder.Services.AddHostedService<ServiceOrderOverdueBackgroundService>();

var jwtSettings = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSettings["Key"]
    ?? throw new InvalidOperationException("La clave 'Jwt:Key' no está configurada.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    // Sin esto, el validador de JWT renombra automaticamente claims estandar
    // (sub -> ClaimTypes.NameIdentifier, email -> ClaimTypes.Email, role ->
    // ClaimTypes.Role) antes de exponerlos en HttpContext.User, dejando
    // ICurrentUserContext.UserId/Email/Role siempre vacios porque busca los
    // nombres cortos originales ("sub", "email", "role").
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
});

builder.Services.AddAuthorization();

var applicationAssembly = typeof(LoginCommand).Assembly;

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(applicationAssembly));
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
// Después de ValidationBehavior a propósito: solo se audita una acción que ya
// pasó validación y terminó de ejecutarse sin lanzar excepción.
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditLoggingBehavior<,>));
builder.Services.AddValidatorsFromAssembly(applicationAssembly);

var app = builder.Build();

// Detrás de Nginx (u otro proxy) que termina TLS: respeta X-Forwarded-Proto/For
// para que el scheme/IP real lleguen a la app (necesario para HttpsRedirection y
// para no romper el flujo HTTPS). Se limpian las redes/proxies conocidos porque el
// proxy llega por la red interna de Docker, no desde loopback.
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Aplica las migraciones pendientes de la base master al arrancar.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.UseHttpsRedirection();

// Antes de TenantResolutionMiddleware a propósito: las peticiones de preflight
// (OPTIONS) no llevan el header X-Tenant-Slug, así que si CORS corriera después
// nunca llegarían a responderse — quedarían cortadas con el 400 de tenant faltante.
app.UseCors(FrontendCorsPolicy);

app.UseMiddleware<TenantResolutionMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Orden del pipeline:
// 1. ForwardedHeaders             -> scheme/IP real desde el reverse proxy
// 2. ExceptionHandlingMiddleware  -> captura cualquier excepción de las etapas siguientes
// 3. Swagger / SwaggerUI          -> solo en Development
// 4. Migración automática de AppDbContext (master) al arrancar
// 5. HttpsRedirection
// 6. Cors                        -> antes de TenantResolutionMiddleware: el preflight
//                                    (OPTIONS) no manda X-Tenant-Slug
// 7. TenantResolutionMiddleware   -> resuelve el tenant antes de auth/negocio
// 8. Authentication
// 9. Authorization
// 10. MapControllers
