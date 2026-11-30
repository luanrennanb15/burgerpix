using System.Threading.RateLimiting;
using BurgerPix.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public int AuthPerMinute { get; set; } = 10;
    public int PaymentsPerMinute { get; set; } = 20;
    public int WebhooksPerMinute { get; set; } = 120;
}

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Payments = "payments";
    public const string Webhooks = "webhooks";

    /// <summary>
    /// Limites por IP (login/cadastro e webhook) e por usuário (pedidos e simulação).
    /// Protegem contra força bruta de senha e evitam estourar o limite de 120 req/min do gateway.
    /// </summary>
    public static IServiceCollection AddBurgerPixRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitOptions>(configuration.GetSection(RateLimitOptions.SectionName));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(Auth, ctx => FixedWindow("ip:" + ClientIp(ctx), Limits(ctx).AuthPerMinute));
            options.AddPolicy(Webhooks, ctx => FixedWindow("ip:" + ClientIp(ctx), Limits(ctx).WebhooksPerMinute));
            options.AddPolicy(Payments, ctx =>
            {
                var key = ctx.User.Identity?.IsAuthenticated == true
                    ? "user:" + ctx.User.GetUserId()
                    : "ip:" + ClientIp(ctx);
                return FixedWindow(key, Limits(ctx).PaymentsPerMinute);
            });

            options.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Muitas requisições",
                        Detail = "Você fez muitas tentativas em pouco tempo. Aguarde um minuto e tente novamente.",
                    },
                });
            };
        });

        return services;
    }

    private static RateLimitOptions Limits(HttpContext ctx) =>
        ctx.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });

    private static string ClientIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
