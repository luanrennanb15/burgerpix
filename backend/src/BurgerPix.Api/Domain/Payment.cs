namespace BurgerPix.Api.Domain;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    public string Method { get; set; } = "pix";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "BRL";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// <summary>Id da cobrança no gateway (ex.: pix_0123...). Fica nulo se o gateway falhou ao criar.</summary>
    public string? GatewayId { get; set; }

    /// <summary>Código Pix "copia e cola" devolvido pelo gateway.</summary>
    public string? PixCode { get; set; }

    public string? FailureReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>
    /// Token de concorrência otimista: se um webhook e uma simulação tentarem alterar
    /// o mesmo pagamento ao mesmo tempo, o segundo recebe erro em vez de sobrescrever o primeiro.
    /// </summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public List<PaymentEvent> Events { get; set; } = [];

    /// <summary>
    /// Único ponto do sistema que muda o status de um pagamento.
    /// Valida a transição, registra o evento no histórico e atualiza o pedido.
    /// </summary>
    public StatusChangeResult ChangeStatus(
        PaymentStatus newStatus,
        PaymentEventSource source,
        DateTimeOffset now,
        string? detail = null)
    {
        if (newStatus == Status)
        {
            return StatusChangeResult.AlreadyInStatus;
        }

        if (!PaymentStatusRules.CanTransition(Status, newStatus))
        {
            return StatusChangeResult.InvalidTransition;
        }

        var previous = Status;
        Status = newStatus;
        UpdatedAt = now;
        ConcurrencyStamp = Guid.NewGuid();

        if (newStatus == PaymentStatus.Approved)
        {
            PaidAt = now;
        }

        if (newStatus is PaymentStatus.Declined or PaymentStatus.Failed or PaymentStatus.Expired)
        {
            FailureReason = detail;
        }

        Events.Add(new PaymentEvent
        {
            PaymentId = Id,
            FromStatus = previous,
            ToStatus = newStatus,
            Source = source,
            Detail = detail,
            CreatedAt = now,
        });

        Order?.ApplyPaymentOutcome(newStatus, now);
        return StatusChangeResult.Changed;
    }
}
