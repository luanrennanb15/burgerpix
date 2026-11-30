using BurgerPix.Api.Gateway;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Background;

/// <summary>
/// Se Gateway__WebhookPublicUrl estiver configurada (ex.: URL do deploy), registra o nosso endpoint
/// de webhook no gateway quando a API sobe. É "melhor esforço": se falhar, a API continua funcionando
/// e o status ainda pode ser atualizado pela simulação, pela consulta e pelo job de expiração.
/// </summary>
public sealed class WebhookRegistrationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<GatewayOptions> options,
    ILogger<WebhookRegistrationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var url = options.Value.WebhookPublicUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var gateway = scope.ServiceProvider.GetRequiredService<IPaymentGateway>();
            var webhookId = await gateway.RegisterWebhookAsync(url, stoppingToken);
            logger.LogInformation("Webhook registrado no gateway (id {WebhookId}) para {Url}", webhookId, url);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Não foi possível registrar o webhook no gateway");
        }
    }
}
