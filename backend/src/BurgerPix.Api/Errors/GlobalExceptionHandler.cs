using BurgerPix.Api.Gateway;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Errors;

/// <summary>
/// Converte qualquer exceção não tratada em uma resposta ProblemDetails (RFC 9457) em português.
/// O cliente nunca recebe stack trace; o detalhe técnico vai só para o log, junto com o traceId.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            NotFoundException e => Problem(StatusCodes.Status404NotFound, "Não encontrado", e.Message),
            BusinessRuleException e => Problem(StatusCodes.Status409Conflict, "Operação não permitida", e.Message),
            FeatureDisabledException e => Problem(StatusCodes.Status403Forbidden, "Funcionalidade desativada", e.Message),
            AuthException e => Problem(e.StatusCode, e.StatusCode switch
            {
                StatusCodes.Status401Unauthorized => "Não autorizado",
                StatusCodes.Status423Locked => "Conta bloqueada temporariamente",
                _ => "Conflito",
            }, e.Message),
            DomainValidationException e => Validation(e.Field, e.Message),
            GatewayException e => Problem(GatewayStatus(e.Kind), "Falha no gateway de pagamento", e.UserMessage),
            DbUpdateConcurrencyException => Problem(
                StatusCodes.Status409Conflict,
                "Conflito de atualização",
                "Este pagamento acabou de ser atualizado por outra operação. Recarregue e tente novamente."),
            UnauthorizedAccessException => Problem(StatusCodes.Status401Unauthorized, "Não autorizado", "Faça login novamente."),
            BadHttpRequestException e => Problem(e.StatusCode, "Requisição inválida", "Não foi possível ler a requisição."),
            _ => Problem(StatusCodes.Status500InternalServerError, "Erro interno", "Ocorreu um erro inesperado. Tente novamente."),
        };

        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        if (status >= 500)
        {
            logger.LogError(exception, "Erro ao processar {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Requisição {Method} {Path} terminou com {Status}: {Message}",
                httpContext.Request.Method, httpContext.Request.Path, status, exception.Message);
        }

        if (exception is GatewayException { Kind: GatewayErrorKind.RateLimited })
        {
            httpContext.Response.Headers.RetryAfter = "10";
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private static int GatewayStatus(GatewayErrorKind kind) => kind switch
    {
        GatewayErrorKind.Timeout => StatusCodes.Status504GatewayTimeout,
        GatewayErrorKind.RateLimited or GatewayErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status502BadGateway,
    };

    private static ProblemDetails Problem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };

    private static ValidationProblemDetails Validation(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] })
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "Dados inválidos",
            Detail = message,
        };
}
