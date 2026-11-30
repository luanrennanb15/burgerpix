namespace BurgerPix.Api.Gateway;

public enum GatewayErrorKind
{
    /// <summary>Token ausente/inválido (401). É erro de configuração nosso, não do cliente.</summary>
    Authentication,

    /// <summary>O gateway recusou os dados enviados (400/404/422).</summary>
    InvalidRequest,

    /// <summary>Limite de 120 requisições/minuto estourado (429).</summary>
    RateLimited,

    /// <summary>Gateway fora do ar ou com erro interno (5xx, falha de rede).</summary>
    Unavailable,

    /// <summary>O gateway não respondeu dentro do tempo limite.</summary>
    Timeout,
}

/// <summary>
/// Erro de comunicação com o gateway. Guarda dois textos: <see cref="Exception.Message"/> com o detalhe
/// técnico (vai só para o log) e <see cref="UserMessage"/>, que pode ser mostrado ao cliente.
/// </summary>
public sealed class GatewayException(
    GatewayErrorKind kind,
    string technicalMessage,
    int? httpStatus = null,
    string? gatewayErrorCode = null,
    Exception? inner = null)
    : Exception(technicalMessage, inner)
{
    public GatewayErrorKind Kind { get; } = kind;
    public int? HttpStatus { get; } = httpStatus;
    public string? GatewayErrorCode { get; } = gatewayErrorCode;

    public string UserMessage => Kind switch
    {
        GatewayErrorKind.RateLimited => "O gateway de pagamento está com muitas requisições. Aguarde alguns segundos e tente novamente.",
        GatewayErrorKind.Timeout => "O gateway de pagamento demorou para responder. Tente novamente.",
        GatewayErrorKind.Unavailable => "O gateway de pagamento está indisponível no momento. Tente novamente em instantes.",
        _ => "Não foi possível processar o pagamento no gateway. Tente novamente mais tarde.",
    };
}
