namespace BurgerPix.Api.Errors;

/// <summary>Recurso não existe ou não pertence ao usuário logado (404).</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>A requisição é válida, mas fere uma regra de negócio (ex.: cancelar pedido já pago) (409).</summary>
public sealed class BusinessRuleException(string message) : Exception(message);

/// <summary>Dados inválidos que só descobrimos consultando o banco (ex.: produto indisponível) (422).</summary>
public sealed class DomainValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

/// <summary>Tentativa de cadastro com e-mail já usado, login inválido etc. (409/401).</summary>
public sealed class AuthException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>Funcionalidade desligada por configuração (ex.: simulação fora do staging) (403).</summary>
public sealed class FeatureDisabledException(string message) : Exception(message);
