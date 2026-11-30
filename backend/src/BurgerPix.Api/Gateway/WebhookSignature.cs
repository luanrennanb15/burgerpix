using System.Security.Cryptography;
using System.Text;

namespace BurgerPix.Api.Gateway;

/// <summary>
/// Assinatura HMAC-SHA256 do corpo do webhook com um segredo compartilhado.
/// Garante que a notificação veio de quem conhece o segredo e que o corpo não foi alterado.
/// Formato do header: <c>X-Webhook-Signature: sha256=&lt;hex&gt;</c>.
/// </summary>
public static class WebhookSignature
{
    public const string HeaderName = "X-Webhook-Signature";
    private const string Prefix = "sha256=";

    public static string Compute(string secret, ReadOnlySpan<byte> body)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return Prefix + Convert.ToHexStringLower(hash);
    }

    public static bool IsValid(string secret, ReadOnlySpan<byte> body, string? receivedHeader)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(receivedHeader))
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(Compute(secret, body));
        var received = Encoding.UTF8.GetBytes(receivedHeader.Trim().ToLowerInvariant());

        // Comparação em tempo constante: evita que um atacante descubra a assinatura medindo o tempo de resposta.
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
