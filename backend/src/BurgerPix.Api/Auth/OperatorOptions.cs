namespace BurgerPix.Api.Auth;

/// <summary>
/// Conta de operador criada automaticamente ao subir a API (Operator__Email e Operator__Password).
/// Se as variáveis não estiverem definidas, nenhuma conta de operador é criada.
/// </summary>
public sealed class OperatorOptions
{
    public const string SectionName = "Operator";

    public string? Email { get; set; }
    public string? Password { get; set; }
    public string Name { get; set; } = "Operador BurgerPix";
}
