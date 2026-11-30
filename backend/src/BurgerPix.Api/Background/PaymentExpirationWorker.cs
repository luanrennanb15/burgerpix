using BurgerPix.Api.Services;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Background;

/// <summary>
/// Job em segundo plano que, a cada N segundos, expira os Pix pendentes que passaram do prazo.
/// Usa um escopo novo a cada execução porque o DbContext não pode ser compartilhado entre threads.
/// </summary>
public sealed class PaymentExpirationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<PaymentOptions> options,
    TimeProvider time,
    ILogger<PaymentExpirationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ExpirationJobEnabled)
        {
            logger.LogInformation("Job de expiração de Pix desativado por configuração");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.ExpirationJobIntervalSeconds), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
                var expired = await payments.ExpireOverduePaymentsAsync(stoppingToken);
                if (expired > 0)
                {
                    logger.LogInformation("{Count} Pix vencido(s) expirado(s)", expired);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Um erro numa rodada não pode derrubar o job: loga e tenta de novo na próxima.
                logger.LogError(ex, "Erro ao expirar pagamentos vencidos");
            }
        }
    }
}
