using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Auth;

/// <summary>Nomes das políticas de autorização e do claim de papel no JWT.</summary>
public static class AuthPolicies
{
    /// <summary>Só usuários com papel Operador.</summary>
    public const string Operator = "operator";

    /// <summary>Nome do claim do JWT que carrega o papel do usuário.</summary>
    public const string RoleClaim = "role";

    public static string RoleName(UserRole role) => role.ToString();
}
