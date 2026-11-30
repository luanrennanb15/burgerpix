using BurgerPix.Api.Contracts;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Services;

/// <summary>Converte entidades do banco em DTOs de resposta. A API nunca expõe as entidades diretamente.</summary>
public static class ResponseMapper
{
    public static UserResponse ToResponse(this User user) => new(user.Id, user.Name, user.Email, user.Role);

    public static ProductResponse ToResponse(this Product p) =>
        new(p.Id, p.Name, p.Description, p.Category, p.Price, p.Tag);

    public static OrderResponse ToResponse(this Order order) => new(
        order.Id,
        order.Code,
        order.Status,
        order.CustomerName,
        order.CustomerPhone,
        order.DeliveryType,
        order.Address,
        order.Notes,
        order.Subtotal,
        order.DeliveryFee,
        order.Total,
        order.CreatedAt,
        order.UpdatedAt,
        CanRetryPayment: order.Status == OrderStatus.PaymentFailed && !order.HasPendingPayment,
        CanCancel: order.Status is OrderStatus.AwaitingPayment or OrderStatus.PaymentFailed,
        Items: order.Items
            .OrderBy(i => i.Id)
            .Select(i => new OrderItemResponse(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal))
            .ToList(),
        CurrentPayment: order.CurrentPayment?.ToResponse(),
        Payments: order.Payments
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => p.ToResponse())
            .ToList());

    public static PaymentResponse ToResponse(this Payment payment) => new(
        payment.Id,
        payment.OrderId,
        payment.Method,
        payment.Amount,
        payment.Currency,
        payment.Status,
        payment.GatewayId,
        payment.PixCode,
        payment.FailureReason,
        payment.CreatedAt,
        payment.ExpiresAt,
        payment.PaidAt,
        payment.Events
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Select(e => new PaymentEventResponse(e.FromStatus, e.ToStatus, e.Source, e.Detail, e.CreatedAt))
            .ToList());
}
