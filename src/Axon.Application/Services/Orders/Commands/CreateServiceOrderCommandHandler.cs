using Axon.Application.Interfaces;
using Axon.Domain.Entities.Services;
using Axon.Domain.Exceptions;
using Axon.Domain.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Services.Orders.Commands;

public class CreateServiceOrderCommandHandler : IRequestHandler<CreateServiceOrderCommand, Guid>
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;

    public CreateServiceOrderCommandHandler(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserContext currentUser)
    {
        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Guid> Handle(CreateServiceOrderCommand request, CancellationToken cancellationToken)
    {
        // El contacto se congela en la orden (RF-05). Si viene del directorio, se
        // toma de ahí; si no, de los campos sueltos del request.
        var name = request.CustomerName;
        var email = request.CustomerEmail;
        var phone = request.CustomerPhone;

        if (request.CustomerId is not null)
        {
            var customer = await _dbContext.ServiceCustomers
                .FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value, cancellationToken)
                ?? throw new DomainException("Cliente no encontrado.");

            name = customer.Name;
            email ??= customer.Email;
            phone ??= customer.Phone;
        }

        var equipmentType = request.Equipment?.Type;
        var inspectionPoints = InspectionTemplates.PointsFor(equipmentType);

        var sequenceNumber = await _dbContext.GetNextServiceOrderNumberAsync(cancellationToken);

        var order = ServiceOrder.Create(
            sequenceNumber,
            _currentUser.UserId,
            request.ReportedProblem,
            name ?? string.Empty,
            request.CustomerId,
            email,
            phone,
            equipmentType,
            request.Equipment?.Brand,
            request.Equipment?.Model,
            request.Equipment?.Serial,
            request.Equipment?.ReceivedAccessories,
            request.Equipment?.UnlockCode,
            request.ServiceAddress,
            request.Notes,
            request.PromisedAt,
            request.AssignedUserId,
            inspectionPoints);

        _dbContext.ServiceOrders.Add(order);
        await _unitOfWork.CommitAsync(cancellationToken);

        return order.Id;
    }
}
