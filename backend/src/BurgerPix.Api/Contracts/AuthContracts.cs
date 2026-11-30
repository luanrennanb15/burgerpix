using System.ComponentModel.DataAnnotations;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Contracts;

public sealed class RegisterRequest
{
    [Required(ErrorMessage = "Informe seu nome.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "O nome deve ter entre 2 e 80 caracteres.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    [StringLength(160, ErrorMessage = "E-mail muito longo.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe uma senha.")]
    [StringLength(72, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 72 caracteres.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "A senha precisa ter pelo menos uma letra e um número.")]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe sua senha.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record UserResponse(Guid Id, string Name, string Email, UserRole Role);

public sealed record AuthResponse(string Token, DateTimeOffset ExpiresAt, UserResponse User);
