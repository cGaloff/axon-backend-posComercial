using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Unit = MediatR.Unit;

namespace Axon.Application.Services.Orders.Commands;

public record ChangeServiceOrderStatusCommand(Guid OrderId, ServiceOrderStatus ToStatus, string? Note) : IRequest<Unit>;

public class ChangeServiceOrderStatusCommandValidator : AbstractValidator<ChangeServiceOrderStatusCommand>
{
    public ChangeServiceOrderStatusCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}

public class ChangeServiceOrderStatusCommandHandler : IRequestHandler<ChangeServiceOrderStatusCommand, Unit>
{
    private const string ApprovePermission = "services:approve";

    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;
    private readonly IPdfService _pdfService;
    private readonly IEmailService _emailService;
    private readonly IWhatsAppService _whatsAppService;
    private readonly ITenantConfigRepository _tenantConfigRepository;

    public ChangeServiceOrderStatusCommandHandler(
        IApplicationDbContext dbContext,
        IUnitOfWork unitOfWork,
        ICurrentUserContext currentUser,
        IPdfService pdfService,
        IEmailService emailService,
        IWhatsAppService whatsAppService,
        ITenantConfigRepository tenantConfigRepository)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _pdfService = pdfService;
        _emailService = emailService;
        _whatsAppService = whatsAppService;
        _tenantConfigRepository = tenantConfigRepository;
    }

    public async Task<Unit> Handle(ChangeServiceOrderStatusCommand request, CancellationToken cancellationToken)
    {
        // Aprobar/rechazar la cotización es decisión del cliente y exige el
        // permiso específico services:approve (no basta services:write).
        var needsApproval = request.ToStatus is ServiceOrderStatus.Aprobado or ServiceOrderStatus.Rechazado;
        if (needsApproval && !_currentUser.HasPermission(ApprovePermission))
        {
            throw new ForbiddenException("No tienes permiso para aprobar o rechazar la cotización.");
        }

        // Items y ficha incluidos: la guarda de "Cotizado" exige al menos una
        // línea, y al pasar a "Listo" se arma el informe para el correo.
        var order = await _dbContext.ServiceOrders
            .Include(o => o.Items)
            .Include(o => o.InspectionPoints)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new DomainException("Orden de servicio no encontrada.");

        order.ChangeStatus(request.ToStatus, _currentUser.UserId, request.Note);
        await _unitOfWork.CommitAsync(cancellationToken);

        // Al quedar lista, se avisa al cliente por correo y WhatsApp con el informe
        // adjunto. Fire-and-forget: la transición ya se persistió; un fallo o demora
        // de SMTP no bloquea la respuesta HTTP. Los métodos capturan toda excepción.
        if (request.ToStatus == ServiceOrderStatus.Listo)
        {
            if (!string.IsNullOrWhiteSpace(order.CustomerEmail))
            {
                _ = NotifyReadyByEmailAsync(order, CancellationToken.None);
            }

            if (!string.IsNullOrWhiteSpace(order.CustomerPhone))
            {
                _ = NotifyReadyByWhatsAppAsync(order);
            }
        }

        return Unit.Value;
    }

    private async Task NotifyReadyByWhatsAppAsync(ServiceOrder order)
    {
        try
        {
            var config = await _tenantConfigRepository.GetAsync();
            var businessName = config?.BusinessName ?? "Nuestro taller";
            await _whatsAppService.SendServiceOrderReadyAsync(
                order.CustomerPhone!, order.CustomerName, order.OrderNumber, businessName);
        }
        catch
        {
            // Best-effort.
        }
    }

    private async Task NotifyReadyByEmailAsync(ServiceOrder order, CancellationToken ct)
    {
        try
        {
            var config = await _tenantConfigRepository.GetAsync();
            if (config is null) return;

            var technicianName = order.AssignedUserId is null
                ? string.Empty
                : await _dbContext.Users
                    .Where(u => u.Id == order.AssignedUserId.Value)
                    .Select(u => u.FullName)
                    .FirstOrDefaultAsync(ct) ?? string.Empty;

            var report = _pdfService.GenerateServiceOrderReport(order, config, technicianName);
            await _emailService.SendServiceOrderReadyAsync(order.CustomerEmail!, order.CustomerName, order, report);
        }
        catch
        {
            // Best-effort; el estado ya cambió y se persistió.
        }
    }
}
