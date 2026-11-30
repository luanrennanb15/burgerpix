using BurgerPix.Api.Contracts;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Errors;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Services;

public sealed class OrderService(AppDbContext db, PaymentService paymentService, TimeProvider time)
{
    /// <summary>
    /// Cria o pedido e já gera o Pix. Preços e taxa de entrega são calculados aqui com os valores do banco;
    /// o front só manda id do produto e quantidade.
    /// </summary>
    public async Task<OrderResponse> CreateAsync(Guid userId, CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("Sessão inválida. Faça login novamente.", StatusCodes.Status401Unauthorized);

        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var items = new List<OrderItem>();
        foreach (var requested in request.Items)
        {
            if (!products.TryGetValue(requested.ProductId, out var product) || !product.IsAvailable)
            {
                throw new DomainValidationException(nameof(request.Items), $"O produto {requested.ProductId} não está disponível.");
            }

            items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = requested.Quantity,
                LineTotal = product.Price * requested.Quantity,
            });
        }

        var deliveryType = request.DeliveryType!.Value;
        var subtotal = items.Sum(i => i.LineTotal);
        var deliveryFee = PricingRules.CalculateDeliveryFee(deliveryType, subtotal);
        var now = time.GetUtcNow();

        var order = new Order
        {
            Code = await GenerateUniqueCodeAsync(cancellationToken),
            UserId = user.Id,
            CustomerName = request.CustomerName.Trim(),
            CustomerEmail = user.Email,
            CustomerPhone = request.CustomerPhone.Trim(),
            DeliveryType = deliveryType,
            Address = deliveryType == DeliveryType.Delivery ? request.Address?.Trim() : null,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Subtotal = subtotal,
            DeliveryFee = deliveryFee,
            Total = subtotal + deliveryFee,
            Status = OrderStatus.AwaitingPayment,
            CreatedAt = now,
            UpdatedAt = now,
            Items = items,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        await paymentService.StartPixPaymentAsync(order, cancellationToken);
        return order.ToResponse();
    }

    public async Task<PagedResponse<OrderSummaryResponse>> ListAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.Orders.AsNoTracking().Where(o => o.UserId == userId);
        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderSummaryResponse(
                o.Id,
                o.Code,
                o.Status,
                o.Total,
                o.Items.Sum(i => i.Quantity),
                o.Payments
                    .OrderByDescending(p => p.CreatedAt)
                    .Select(p => (PaymentStatus?)p.Status)
                    .FirstOrDefault(),
                o.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResponse<OrderSummaryResponse>(items, page, pageSize, total);
    }

    public async Task<OrderResponse> GetAsync(Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        (await LoadForUserAsync(userId, orderId, cancellationToken)).ToResponse();

    /// <summary>Gera um novo Pix para um pedido cujo pagamento anterior foi recusado, falhou ou expirou.</summary>
    public async Task<OrderResponse> RetryPaymentAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadForUserAsync(userId, orderId, cancellationToken);
        if (order.Status != OrderStatus.PaymentFailed || order.HasPendingPayment)
        {
            throw new BusinessRuleException("Só é possível gerar um novo Pix para pedidos com pagamento recusado, com falha ou expirado.");
        }

        await paymentService.StartPixPaymentAsync(order, cancellationToken);
        return order.ToResponse();
    }

    public async Task<OrderResponse> CancelAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadForUserAsync(userId, orderId, cancellationToken);
        if (order.Status is not (OrderStatus.AwaitingPayment or OrderStatus.PaymentFailed))
        {
            throw new BusinessRuleException("Este pedido não pode mais ser cancelado.");
        }

        var pending = order.Payments.FirstOrDefault(p => p.Status == PaymentStatus.Pending);
        if (pending is not null)
        {
            await paymentService.CancelAsync(pending, cancellationToken);
        }
        else
        {
            order.Status = OrderStatus.Cancelled;
            order.UpdatedAt = time.GetUtcNow();
        }

        await db.SaveChangesAsync(cancellationToken);
        return order.ToResponse();
    }

    private async Task<Order> LoadForUserAsync(Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        await db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payments).ThenInclude(p => p.Events)
            .SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, cancellationToken)
        ?? throw new NotFoundException("Pedido não encontrado.");

    private async Task<string> GenerateUniqueCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = OrderCodeGenerator.Generate();
            if (!await db.Orders.AnyAsync(o => o.Code == code, cancellationToken))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Não foi possível gerar um código único para o pedido.");
    }
}
