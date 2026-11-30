using System.ComponentModel.DataAnnotations;

namespace BurgerPix.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "burgerpix-api";

    [Required]
    public string Audience { get; set; } = "burgerpix-web";

    /// <summary>Chave de assinatura HMAC-SHA256. Vem da variável Jwt__Secret.</summary>
    [Required(ErrorMessage = "Configure a variável Jwt__Secret.")]
    [MinLength(32, ErrorMessage = "Jwt__Secret precisa ter pelo menos 32 caracteres.")]
    public string Secret { get; set; } = string.Empty;

    [Range(5, 1440)]
    public int ExpirationMinutes { get; set; } = 120;
}
