namespace BurgerPix.Api.Domain;

/// <summary>Linha do histórico (auditoria) de um pagamento: de qual status para qual, e quem mudou.</summary>
public class PaymentEvent
{
    public long Id { get; set; }
    public Guid PaymentId { get; set; }

    /// <summary>Nulo no primeiro evento (criação do pagamento).</summary>
    public PaymentStatus? FromStatus { get; set; }

    public PaymentStatus ToStatus { get; set; }
    public PaymentEventSource Source { get; set; }
    public string? Detail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
