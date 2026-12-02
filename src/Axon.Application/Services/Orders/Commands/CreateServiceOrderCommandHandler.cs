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
        var name = request.CustomerName;
        var email = request.CustomerEmail;
        var phone = request.CustomerPhone;
        var customerId = request.CustomerId;

        if (customerId is not null)
        {
            var customer = await _dbContext.ServiceCustomers
                .FirstOrDefaultAsync(c => c.Id == customerId.Value, cancellationToken)
                ?? throw new DomainException("Cliente no encontrado.");

            name = customer.Name;
            email ??= customer.Email;
            phone ??= customer.Phone;
        }
        else if (!string.IsNullOrWhiteSpace(name))
        {
            var doc = request.CustomerDocumentNumber?.Trim();
            var ph = phone?.Trim();
            var em = email?.Trim();

            var existingCustomer = await _dbContext.ServiceCustomers
                .Where(c => c.IsActive)
                .Where(c =>
                    (!string.IsNullOrEmpty(doc) && c.DocumentNumber == doc) ||
                    (!string.IsNullOrEmpty(ph) && c.Phone == ph) ||
                    (!string.IsNullOrEmpty(em) && c.Email == em))
                .FirstOrDefaultAsync(cancellationToken);

            if (existingCustomer is not null)
            {
                customerId = existingCustomer.Id;
            }
            else
            {
                var newCustomer = ServiceCustomer.Create(
                    name, request.CustomerDocumentNumber, email, phone);
                _dbContext.ServiceCustomers.Add(newCustomer);
                await _unitOfWork.CommitAsync(cancellationToken);
                customerId = newCustomer.Id;
            }
        }

        var equipmentType = request.Equipment?.Type;
        var inspectionPoints = InspectionTemplates.PointsFor(equipmentType);

        var sequenceNumber = await _dbContext.GetNextServiceOrderNumberAsync(cancellationToken);

        var order = ServiceOrder.Create(
            sequenceNumber,
            _currentUser.UserId,
            request.ReportedProblem,
            name ?? string.Empty,
            customerId,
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
