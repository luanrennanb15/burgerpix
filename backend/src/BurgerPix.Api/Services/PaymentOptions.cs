using System.ComponentModel.DataAnnotations;

namespace BurgerPix.Api.Services;

public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>Tempo para o cliente pagar o Pix antes de ele expirar (regra nossa).</summary>
    [Range(1, 1440)]
    public int PixExpirationMinutes { get; set; } = 15;

    /// <summary>Liga o job em segundo plano que expira Pix vencidos.</summary>
    public bool ExpirationJobEnabled { get; set; } = true;

    [Range(5, 3600)]
    public int ExpirationJobIntervalSeconds { get; set; } = 30;
}
