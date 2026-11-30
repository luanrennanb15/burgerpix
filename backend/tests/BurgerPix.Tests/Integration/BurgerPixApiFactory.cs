using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Gateway;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BurgerPix.Tests.Integration;

/// <summary>
/// Sobe a API inteira em memória para os testes: banco EF InMemory, gateway falso e relógio controlável.
/// </summary>
public sealed class BurgerPixApiFactory : WebApplicationFactory<Program>
{
    public const string WebhookSecret = "segredo-de-webhook-dos-testes";
    public const string OperatorEmail = "operador@burgerpix.test";
    public const string OperatorPassword = "senha-do-operador-123";

    private readonly string _databaseName = "burgerpix-tests-" + Guid.NewGuid();

    public FakePaymentGateway Gateway { get; } = new();
    // Começa no horário real porque a validação do JWT usa o relógio do sistema.
    public ManualTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Sem logs no console durante os testes: o resultado fica limpo (falhas continuam aparecendo).
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gateway:Token"] = "token-de-teste",
            ["Gateway:WebhookSecret"] = WebhookSecret,
            ["Gateway:EnableSimulation"] = "true",
            ["Jwt:Secret"] = "chave-jwt-dos-testes-com-mais-de-32-caracteres",
            ["Payments:ExpirationJobEnabled"] = "false",
            ["Payments:PixExpirationMinutes"] = "15",
            ["RateLimiting:AuthPerMinute"] = "1000",
            ["RateLimiting:PaymentsPerMinute"] = "1000",
            ["Operator:Email"] = OperatorEmail,
            ["Operator:Password"] = OperatorPassword,
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(Gateway);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    /// <summary>HttpClient autenticado com a conta de operador criada na inicialização.</summary>
    public async Task<HttpClient> CreateOperatorClientAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = OperatorEmail, password = OperatorPassword });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    /// <summary>Cria um usuário novo e devolve um HttpClient já autenticado com o token dele.</summary>
    public async Task<HttpClient> CreateAuthenticatedClientAsync(string? email = null)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Cliente Teste",
            email = email ?? $"cliente-{Guid.NewGuid():N}@teste.com",
            password = "senhaForte123",
        });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }
}

/// <summary>
/// Relógio que os testes podem avançar (ex.: para fazer um Pix vencer).
/// Anda 1 ms a cada leitura, como um relógio real, para dois registros nunca terem o mesmo horário.
/// </summary>
public sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _lock = new();
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            _now = _now.AddMilliseconds(1);
            return _now;
        }
    }

    public void Advance(TimeSpan delta)
    {
        lock (_lock)
        {
            _now = _now.Add(delta);
        }
    }
}

/// <summary>
/// Gateway falso que se comporta como o staging do Juntos Se Faz, sem fazer chamadas HTTP.
/// Registra as chamadas para os testes conferirem o que foi enviado.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public ConcurrentQueue<CreatePixChargeCommand> CreatedCharges { get; } = new();
    public ConcurrentQueue<(string GatewayId, GatewayAction Action)> Actions { get; } = new();

    /// <summary>Se preenchido, a próxima criação de Pix lança esta exceção (simula gateway fora do ar).</summary>
    public GatewayException? FailNextCreateWith { get; set; }

    public Task<GatewayCharge> CreatePixChargeAsync(CreatePixChargeCommand command, CancellationToken cancellationToken)
    {
        if (FailNextCreateWith is { } failure)
        {
            FailNextCreateWith = null;
            throw failure;
        }

        CreatedCharges.Enqueue(command);
        var id = "pix_" + Guid.NewGuid().ToString("N")[..16];
        return Task.FromResult(new GatewayCharge(id, PaymentStatus.Pending, "pending", "SIMULATED_PIX_NOT_PAYABLE_" + id, true));
    }

    public Task<GatewayCharge> GetChargeAsync(string gatewayId, CancellationToken cancellationToken) =>
        Task.FromResult(new GatewayCharge(gatewayId, PaymentStatus.Pending, "pending", null, true));

    public Task<GatewayCharge> ExecuteActionAsync(string gatewayId, GatewayAction action, string? reason, CancellationToken cancellationToken)
    {
        Actions.Enqueue((gatewayId, action));
        var raw = action switch
        {
            GatewayAction.Approve => "approved",
            GatewayAction.Decline => "declined",
            GatewayAction.Expire => "expired",
            GatewayAction.Cancel => "cancelled",
            GatewayAction.Refund => "refunded",
            _ => "pending",
        };
        return Task.FromResult(new GatewayCharge(gatewayId, GatewayStatusMapper.Map(raw)!.Value, raw, null, true));
    }

    public Task<string?> RegisterWebhookAsync(string url, CancellationToken cancellationToken) =>
        Task.FromResult<string?>("webhooks_fake");
}
