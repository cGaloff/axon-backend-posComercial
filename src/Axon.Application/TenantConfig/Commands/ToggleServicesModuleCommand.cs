using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Unit = MediatR.Unit;

namespace Axon.Application.TenantConfig.Commands;

public record ToggleServicesModuleCommand(bool Enabled) : IRequest<Unit>;

public class ToggleServicesModuleCommandHandler : IRequestHandler<ToggleServicesModuleCommand, Unit>
{
    private readonly ITenantConfigRepository _tenantConfigRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ToggleServicesModuleCommandHandler(ITenantConfigRepository tenantConfigRepository, IUnitOfWork unitOfWork)
    {
        _tenantConfigRepository = tenantConfigRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(ToggleServicesModuleCommand request, CancellationToken cancellationToken)
    {
        var config = await _tenantConfigRepository.GetAsync()
            ?? throw new DomainException("Configuración del negocio no encontrada.");

        config.SetServicesEnabled(request.Enabled);
        _tenantConfigRepository.Update(config);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Unit.Value;
    }
}
