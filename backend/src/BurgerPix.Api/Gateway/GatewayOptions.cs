using System.ComponentModel.DataAnnotations;

namespace BurgerPix.Api.Gateway;

/// <summary>
/// Configuração do gateway Juntos Se Faz. Os valores vêm de variáveis de ambiente
/// (Gateway__Token, Gateway__WebhookSecret...) e nunca ficam no repositório.
/// </summary>
public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    [Required, Url]
    public string BaseUrl { get; set; } = "https://www.juntosefaz.com.br/gateway/api/v1";

    /// <summary>Token Bearer de staging gerado no painel do Juntos Se Faz.</summary>
    [Required(ErrorMessage = "Configure a variável Gateway__Token com o token de staging do Juntos Se Faz.")]
    public string Token { get; set; } = string.Empty;

    /// <summary>Segredo compartilhado usado para validar a assinatura HMAC dos webhooks.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>URL pública do nosso endpoint de webhook. Se preenchida, é registrada no gateway ao iniciar.</summary>
    public string? WebhookPublicUrl { get; set; }

    /// <summary>Libera os botões "Simular aprovação/recusa/expiração" (só faz sentido em staging).</summary>
    public bool EnableSimulation { get; set; } = true;

    [Range(3, 60)]
    public int TimeoutSeconds { get; set; } = 15;
}
