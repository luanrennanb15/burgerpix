namespace BurgerPix.Api.Domain;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Código curto e legível mostrado ao cliente (ex.: BP-7K3D9Q).</summary>
    public string Code { get; set; } = string.Empty;

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public DeliveryType DeliveryType { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }

    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal Total { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.AwaitingPayment;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];

    /// <summary>Pagamento mais recente do pedido (o que aparece na tela).</summary>
    public Payment? CurrentPayment => Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

    public bool HasPendingPayment => Payments.Any(p => p.Status == PaymentStatus.Pending);

    /// <summary>
    /// Atualiza o status do pedido de acordo com o resultado do pagamento.
    /// É chamado pelo próprio <see cref="Payment"/> sempre que o status dele muda.
    /// </summary>
    internal void ApplyPaymentOutcome(PaymentStatus paymentStatus, DateTimeOffset now)
    {
        var newStatus = paymentStatus switch
        {
            PaymentStatus.Approved => OrderStatus.Paid,
            PaymentStatus.Declined or PaymentStatus.Failed or PaymentStatus.Expired => OrderStatus.PaymentFailed,
            PaymentStatus.Cancelled => OrderStatus.Cancelled,
            PaymentStatus.Refunded => OrderStatus.Refunded,
            _ => OrderStatus.AwaitingPayment,
        };

        // Um pedido cancelado não "volta a viver" por causa de um evento atrasado de pagamento recusado.
        if (Status == OrderStatus.Cancelled && newStatus == OrderStatus.PaymentFailed)
        {
            return;
        }

        Status = newStatus;
        UpdatedAt = now;
    }
}
