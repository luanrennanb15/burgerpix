using BurgerPix.Api.Contracts;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Errors;
using BurgerPix.Api.Gateway;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Services;

/// <summary>
/// Regras de pagamento: criar o Pix no gateway, consultar, simular, cancelar,
/// processar webhooks e expirar cobranças vencidas.
///
/// Ponto importante: o staging do Juntos Se Faz é simulado e o GET /pix/{id} não devolve o status real
/// (ele só ecoa o id). Por isso o NOSSO banco é a fonte da verdade do status, e toda mudança
/// passa por <see cref="Payment.ChangeStatus"/>, que valida a transição e grava o histórico.
/// </summary>
public sealed class PaymentService(
    AppDbContext db,
    IPaymentGateway gateway,
    IOptions<PaymentOptions> paymentOptions,
    IOptions<GatewayOptions> gatewayOptions,
    TimeProvider time,
    ILogger<PaymentService> logger)
{
    /// <summary>
    /// Cria um pagamento pendente para o pedido, pede o Pix ao gateway e salva o resultado.
    /// O pagamento é salvo ANTES de chamar o gateway: assim nunca existe cobrança no gateway
    /// sem registro do nosso lado. Se o gateway falhar, o pagamento fica como "Failed" e o
    /// cliente pode tentar de novo.
    /// </summary>
    public async Task<Payment> StartPixPaymentAsync(Order order, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var payment = new Payment
        {
            OrderId = order.Id,
            Order = order,
            Amount = order.Total,
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddMinutes(paymentOptions.Value.PixExpirationMinutes),
        };
        payment.Events.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            ToStatus = PaymentStatus.Pending,
            Source = PaymentEventSource.Api,
            Detail = "Pix solicitado ao gateway",
            CreatedAt = now,
        });

        // Add explícito: o Id (Guid) já vem preenchido, então o EF precisa saber que é um registro novo.
        db.Payments.Add(payment);
        order.Status = OrderStatus.AwaitingPayment;
        order.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var charge = await gateway.CreatePixChargeAsync(
                new CreatePixChargeCommand(
                    Amount: order.Total,
                    Reference: payment.Id.ToString("N"),
                    Description: $"Pedido {order.Code} - BurgerPix",
                    CustomerName: order.CustomerName,
                    CustomerEmail: order.CustomerEmail,
                    Metadata: new Dictionary<string, string>
                    {
                        ["order_id"] = order.Id.ToString(),
                        ["order_code"] = order.Code,
                    }),
                cancellationToken);

            payment.GatewayId = charge.Id;
            payment.PixCode = charge.PixCode;
            payment.UpdatedAt = time.GetUtcNow();
            payment.ConcurrencyStamp = Guid.NewGuid();

            if (charge.Status != PaymentStatus.Pending)
            {
                payment.ChangeStatus(charge.Status, PaymentEventSource.Gateway, time.GetUtcNow(),
                    $"Gateway criou a cobrança com status '{charge.RawStatus}'");
            }
        }
        catch (GatewayException ex)
        {
            logger.LogWarning(ex, "Falha ao criar o Pix do pedido {OrderCode} no gateway", order.Code);
            payment.ChangeStatus(PaymentStatus.Failed, PaymentEventSource.Gateway, time.GetUtcNow(), ex.UserMessage);
        }

        // CancellationToken.None: se o cliente fechar a aba agora, ainda assim gravamos o id da cobrança
        // que o gateway já criou, para não perder o vínculo.
        await db.SaveChangesAsync(CancellationToken.None);
        return payment;
    }

    /// <summary>
    /// Consulta um pagamento. Com <paramref name="syncWithGateway"/> = true, também consulta o gateway
    /// e aplica o status devolvido, se for uma transição válida.
    /// </summary>
    public async Task<PaymentResponse> GetAsync(Guid userId, Guid paymentId, bool syncWithGateway, CancellationToken cancellationToken)
    {
        var payment = await LoadForUserAsync(userId, paymentId, cancellationToken);
        if (syncWithGateway)
        {
            await SyncWithGatewayAsync(payment, cancellationToken);
        }

        return payment.ToResponse();
    }

    /// <summary>Lista pagamentos de todos os clientes para o painel do operador (mais recentes primeiro).</summary>
    public async Task<IReadOnlyList<OperatorPaymentResponse>> ListForOperatorAsync(
        PaymentStatus? status,
        CancellationToken cancellationToken)
    {
        var query = db.Payments.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(p => p.Status == status);
        }

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Take(50)
            .Select(p => new OperatorPaymentResponse(
                p.Id,
                p.OrderId,
                p.Order!.Code,
                p.Order.CustomerName,
                p.Amount,
                p.Status,
                p.GatewayId,
                p.CreatedAt,
                p.ExpiresAt))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Consulta o gateway (GET /pix/{id}) e aplica o status devolvido, se for uma transição válida.</summary>
    public async Task<PaymentResponse> SyncForOperatorAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await LoadAsync(paymentId, cancellationToken);
        await SyncWithGatewayAsync(payment, cancellationToken);
        return payment.ToResponse();
    }

    private async Task SyncWithGatewayAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (payment is not { Status: PaymentStatus.Pending, GatewayId: not null })
        {
            return;
        }

        var charge = await gateway.GetChargeAsync(payment.GatewayId, cancellationToken);
        var result = payment.ChangeStatus(charge.Status, PaymentEventSource.Gateway, time.GetUtcNow(),
            $"Consulta ao gateway retornou '{charge.RawStatus}'");
        if (result == StatusChangeResult.Changed)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Pede ao gateway (staging) para aprovar, recusar ou expirar a cobrança e aplica o status devolvido.
    /// Faz o papel do banco/cliente pagando, já que o Pix de staging não pode ser pago de verdade.
    /// Só operadores chegam aqui (a regra de permissão fica no controller).
    /// </summary>
    public async Task<PaymentResponse> SimulateAsync(
        Guid paymentId,
        SimulationAction action,
        CancellationToken cancellationToken)
    {
        if (!gatewayOptions.Value.EnableSimulation)
        {
            throw new FeatureDisabledException("A simulação de pagamento está desativada neste ambiente.");
        }

        var payment = await LoadAsync(paymentId, cancellationToken);
        if (payment.Status != PaymentStatus.Pending)
        {
            throw new BusinessRuleException("Só é possível simular pagamentos pendentes.");
        }

        if (payment.GatewayId is null)
        {
            throw new BusinessRuleException("Este pagamento não chegou a ser registrado no gateway.");
        }

        var gatewayAction = action switch
        {
            SimulationAction.Approve => GatewayAction.Approve,
            SimulationAction.Decline => GatewayAction.Decline,
            SimulationAction.Expire => GatewayAction.Expire,
            _ => throw new DomainValidationException("action", "Ação de simulação inválida."),
        };

        var charge = await gateway.ExecuteActionAsync(payment.GatewayId, gatewayAction, "Simulação pelo BurgerPix", cancellationToken);
        var result = payment.ChangeStatus(charge.Status, PaymentEventSource.Simulation, time.GetUtcNow(),
            $"Gateway respondeu '{charge.RawStatus}' à ação '{gatewayAction.ToPath()}'");

        if (result == StatusChangeResult.InvalidTransition)
        {
            throw new BusinessRuleException($"O gateway devolveu o status '{charge.RawStatus}', que não é válido para um pagamento pendente.");
        }

        await db.SaveChangesAsync(cancellationToken);
        return payment.ToResponse();
    }

    /// <summary>Cancela a cobrança no gateway e só então marca como cancelada aqui.</summary>
    public async Task CancelAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (payment.GatewayId is not null)
        {
            // Se o gateway não confirmar o cancelamento, a exceção sobe e nada muda aqui:
            // seria perigoso cancelar só do nosso lado uma cobrança que ainda pode ser paga.
            await gateway.ExecuteActionAsync(payment.GatewayId, GatewayAction.Cancel, "Cancelado pelo cliente", cancellationToken);
        }

        payment.ChangeStatus(PaymentStatus.Cancelled, PaymentEventSource.Customer, time.GetUtcNow(), "Pedido cancelado pelo cliente");
    }

    /// <summary>
    /// Processa uma notificação do gateway. É idempotente: receber o mesmo evento duas vezes não
    /// duplica nada, e eventos fora de ordem (ex.: "declined" depois de "approved") são ignorados.
    /// </summary>
    public async Task<WebhookAckResponse> HandleWebhookAsync(GatewayWebhookPayload payload, CancellationToken cancellationToken)
    {
        var newStatus = GatewayStatusMapper.Map(payload.Status);
        if (newStatus is null)
        {
            return new WebhookAckResponse("ignored", $"Status '{payload.Status}' não altera pagamentos.");
        }

        var payment = await db.Payments
            .Include(p => p.Order)
            .SingleOrDefaultAsync(p => p.GatewayId == payload.Id, cancellationToken);

        if (payment is null)
        {
            logger.LogWarning("Webhook para cobrança desconhecida {GatewayId}", payload.Id);
            return new WebhookAckResponse("ignored", "Cobrança não encontrada.");
        }

        var previous = payment.Status;
        var result = payment.ChangeStatus(newStatus.Value, PaymentEventSource.Webhook, time.GetUtcNow(),
            $"Webhook do gateway: '{payload.Status}'");

        switch (result)
        {
            case StatusChangeResult.Changed:
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Webhook atualizou {GatewayId}: {From} -> {To}", payload.Id, previous, newStatus);
                return new WebhookAckResponse("processed");
            case StatusChangeResult.AlreadyInStatus:
                return new WebhookAckResponse("duplicate", "O pagamento já estava neste status.");
            default:
                logger.LogWarning("Webhook ignorado para {GatewayId}: transição {From} -> {To} não permitida", payload.Id, previous, newStatus);
                return new WebhookAckResponse("ignored", $"Transição {previous} -> {newStatus} não permitida.");
        }
    }

    /// <summary>Expira os Pix pendentes cujo prazo passou. Chamado pelo job em segundo plano.</summary>
    public async Task<int> ExpireOverduePaymentsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var overdue = await db.Payments
            .Include(p => p.Order)
            .Where(p => p.Status == PaymentStatus.Pending && p.ExpiresAt <= now)
            .OrderBy(p => p.ExpiresAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        var expired = 0;
        foreach (var payment in overdue)
        {
            if (payment.GatewayId is not null)
            {
                try
                {
                    await gateway.ExecuteActionAsync(payment.GatewayId, GatewayAction.Expire, "Pix vencido", cancellationToken);
                }
                catch (GatewayException ex)
                {
                    // O prazo é regra nossa: mesmo sem resposta do gateway, o Pix vencido deixa de valer aqui.
                    logger.LogWarning(ex, "Não foi possível expirar {GatewayId} no gateway; expirando só localmente", payment.GatewayId);
                }
            }

            payment.ChangeStatus(PaymentStatus.Expired, PaymentEventSource.ExpirationJob, time.GetUtcNow(),
                $"Pix não pago em {paymentOptions.Value.PixExpirationMinutes} minutos");

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                expired++;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Um webhook ou simulação mudou este pagamento ao mesmo tempo. Descarta a nossa alteração;
                // o status gravado por eles prevalece.
                logger.LogInformation("Pagamento {PaymentId} mudou durante a expiração; ignorando", payment.Id);
                foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                {
                    entry.State = EntityState.Detached;
                }
            }
        }

        return expired;
    }

    private async Task<Payment> LoadAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.Payments
            .Include(p => p.Order)
            .Include(p => p.Events)
            .SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
        ?? throw new NotFoundException("Pagamento não encontrado.");

    private async Task<Payment> LoadForUserAsync(Guid userId, Guid paymentId, CancellationToken cancellationToken) =>
        await db.Payments
            .Include(p => p.Order)
            .Include(p => p.Events)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.Order!.UserId == userId, cancellationToken)
        ?? throw new NotFoundException("Pagamento não encontrado.");
}
