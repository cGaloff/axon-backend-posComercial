using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using MediatRUnit = MediatR.Unit;

namespace Axon.Application.TenantConfig.Commands;

public record UpdateWhatsAppTemplateCommand(string? Template) : IRequest<MediatRUnit>;

public class UpdateWhatsAppTemplateCommandHandler : IRequestHandler<UpdateWhatsAppTemplateCommand, MediatRUnit>
{
    private readonly ITenantConfigRepository _tenantConfigRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateWhatsAppTemplateCommandHandler(ITenantConfigRepository tenantConfigRepository, IUnitOfWork unitOfWork)
    {
        _tenantConfigRepository = tenantConfigRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<MediatRUnit> Handle(UpdateWhatsAppTemplateCommand request, CancellationToken cancellationToken)
    {
        var config = await _tenantConfigRepository.GetAsync()
            ?? throw new DomainException("Configuración del tenant no encontrada");

        config.SetWhatsAppMessageTemplate(request.Template);

        _tenantConfigRepository.Update(config);
        await _unitOfWork.CommitAsync(cancellationToken);

        return MediatRUnit.Value;
    }
}
