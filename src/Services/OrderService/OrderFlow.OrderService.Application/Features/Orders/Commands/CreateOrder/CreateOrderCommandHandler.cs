using MediatR;
using Microsoft.Extensions.Logging;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Application.Interfaces.Persistence;
using OrderFlow.OrderService.Domain.Entities;
using OrderFlow.OrderService.Application.Interfaces.Repositories;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.OrderService.Application.Interfaces.Messaging;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CreateOrder;

public sealed class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, CreateOrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEventPublisher _eventPublisher;
    private readonly ILogger<CreateOrderCommandHandler> _logger;

    public CreateOrderCommandHandler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        IEventPublisher eventPublisher,
        ILogger<CreateOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<CreateOrderResponse> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (await FindReplayAsync(request, cancellationToken) is { } replay)
            return replay;

        var order = Order.Create(
            request.CustomerName,
            request.Email,
            request.TotalPrice,
            request.Sku,
            request.Quantity,
            request.IdempotencyKey);
        await _orderRepository.AddAsync(order, cancellationToken);

        await _eventPublisher.PublishAsync(
            new OrderCreatedEvent(
                order.Id, order.CustomerName, order.Email, order.TotalPrice, order.CreatedAt, order.Sku, order.Quantity),
            cancellationToken);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException) when (request.IdempotencyKey is not null)
        {
            // Two identical requests arrived together and the other one was saved first.
            // The unique index decided the winner; return its order.
            return await FindReplayAsync(request, cancellationToken) ?? throw new InvalidOperationException(
                "The idempotency key was taken but its order could not be found.");
        }

        _logger.LogInformation(
            "Order and Outbox event saved successfully. OrderId: {OrderId}",
            order.Id);

        return CreateOrderResponse.From(order);
    }

    private async Task<CreateOrderResponse?> FindReplayAsync(
        CreateOrderCommand request,
        CancellationToken cancellationToken)
    {
        if (request.IdempotencyKey is null)
            return null;

        var existing = await _orderRepository.GetByIdempotencyKeyAsync(request.IdempotencyKey, cancellationToken);
        if (existing is null)
            return null;

        var sameRequest = existing.CustomerName == request.CustomerName
            && existing.Email == request.Email
            && existing.TotalPrice == request.TotalPrice
            && existing.Sku == request.Sku
            && existing.Quantity == request.Quantity;

        if (!sameRequest)
            throw new IdempotencyKeyReusedException();

        _logger.LogInformation("Repeated request; returning existing order {OrderId}", existing.Id);
        return CreateOrderResponse.From(existing, replayed: true);
    }
}
