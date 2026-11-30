using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Gateway;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BurgerPix.Tests.Integration;

public class AuthAndMenuTests(BurgerPixApiFactory factory) : IClassFixture<BurgerPixApiFactory>
{
    [Fact]
    public async Task Menu_is_public_and_seeded()
    {
        var products = await factory.CreateClient()
            .GetFromJsonAsync<List<ProductResponse>>("/api/products", BurgerPixApiFactory.Json);

        Assert.NotNull(products);
        Assert.Equal(10, products.Count);
        Assert.Equal(ProductCategory.Burger, products[0].Category);
    }

    [Fact]
    public async Task Register_login_and_me()
    {
        var client = factory.CreateClient();
        var email = $"ana-{Guid.NewGuid():N}@teste.com";

        var register = await client.PostAsJsonAsync("/api/auth/register", new { name = "Ana", email, password = "abc12345" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = email.ToUpperInvariant(), password = "abc12345" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>(BurgerPixApiFactory.Json);

        client.DefaultRequestHeaders.Authorization = new("Bearer", auth!.Token);
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", BurgerPixApiFactory.Json);
        Assert.Equal(email, me!.Email);
        Assert.Equal(UserRole.Customer, me.Role);
    }

    [Fact]
    public async Task Account_is_locked_after_five_wrong_passwords()
    {
        var client = factory.CreateClient();
        var email = $"trava-{Guid.NewGuid():N}@teste.com";
        await client.PostAsJsonAsync("/api/auth/register", new { name = "Teste", email, password = "certa1234" });

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "errada123" });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var fifth = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "errada123" });
        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);

        // Bloqueada: nem a senha certa entra.
        var correctWhileLocked = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "certa1234" });
        Assert.Equal(HttpStatusCode.Locked, correctWhileLocked.StatusCode);

        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        try
        {
            var afterLockout = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "certa1234" });
            Assert.Equal(HttpStatusCode.OK, afterLockout.StatusCode);
        }
        finally
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(-16));
        }
    }

    [Fact]
    public async Task Successful_login_resets_failed_attempts()
    {
        var client = factory.CreateClient();
        var email = $"reset-{Guid.NewGuid():N}@teste.com";
        await client.PostAsJsonAsync("/api/auth/register", new { name = "Teste", email, password = "certa1234" });

        for (var round = 0; round < 2; round++)
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await client.PostAsJsonAsync("/api/auth/login", new { email, password = "errada123" });
            }

            var ok = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "certa1234" });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }
    }

    [Fact]
    public async Task Passwords_are_hashed_with_210k_pbkdf2_iterations()
    {
        using var scope = factory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var hash = Convert.FromBase64String(hasher.HashPassword(new User(), "qualquer1234"));

        // Formato do Identity v3: [0x01][algoritmo: 4 bytes][iterações: 4 bytes big-endian]...
        Assert.Equal(0x01, hash[0]);
        Assert.Equal(210_000, BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(5, 4)));
    }

    [Fact]
    public async Task Duplicate_email_returns_409()
    {
        var client = factory.CreateClient();
        var email = $"dup-{Guid.NewGuid():N}@teste.com";
        await client.PostAsJsonAsync("/api/auth/register", new { name = "Ana", email, password = "abc12345" });

        var second = await client.PostAsJsonAsync("/api/auth/register", new { name = "Ana 2", email, password = "abc12345" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401_with_generic_message()
    {
        var client = factory.CreateClient();
        var email = $"bia-{Guid.NewGuid():N}@teste.com";
        await client.PostAsJsonAsync("/api/auth/register", new { name = "Bia", email, password = "abc12345" });

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "errada123" });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        var problem = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("E-mail ou senha incorretos.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Weak_password_returns_validation_problem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { name = "Caio", email = "caio@teste.com", password = "12345678" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Orders_require_authentication()
    {
        var response = await factory.CreateClient().GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}

public class OrderAndPaymentTests(BurgerPixApiFactory factory) : IClassFixture<BurgerPixApiFactory>
{
    private static object NewOrder(string deliveryType = "delivery", string? address = "Rua das Flores, 100", params (int ProductId, int Quantity)[] items)
    {
        // Padrão: 2 x Smash Clássico (id 1) + 1 x Refrigerante (id 7)
        (int ProductId, int Quantity)[] chosen = items.Length == 0 ? [(1, 2), (7, 1)] : items;
        return new
        {
            items = chosen.Select(i => new { productId = i.ProductId, quantity = i.Quantity }),
            customerName = "Maria Silva",
            customerPhone = "(15) 99999-0000",
            deliveryType,
            address,
            notes = "Sem cebola",
        };
    }

    private static async Task<OrderResponse> CreateOrderAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync("/api/orders", body ?? NewOrder());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>(BurgerPixApiFactory.Json))!;
    }

    [Fact]
    public async Task Create_order_calculates_totals_on_server_and_creates_pix()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var order = await CreateOrderAsync(client);

        // 2 x Smash Clássico (29,90) + 1 x Refrigerante (6,90) = 66,70 + entrega 7,90
        Assert.Equal(66.70m, order.Subtotal);
        Assert.Equal(7.90m, order.DeliveryFee);
        Assert.Equal(74.60m, order.Total);
        Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
        Assert.Matches("^BP-", order.Code);

        var payment = Assert.IsType<PaymentResponse>(order.CurrentPayment);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.StartsWith("pix_", payment.GatewayId);
        Assert.StartsWith("SIMULATED_PIX", payment.PixCode);

        var sent = factory.Gateway.CreatedCharges.Single(c => c.Reference == payment.Id.ToString("N"));
        Assert.Equal(74.60m, sent.Amount);
        Assert.Equal(order.Code, sent.Metadata["order_code"]);
    }

    [Fact]
    public async Task Delivery_is_free_from_80_reais()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var order = await CreateOrderAsync(client, NewOrder(items: [(2, 3)])); // 3 x 36,90 = 110,70

        Assert.Equal(0m, order.DeliveryFee);
        Assert.Equal(110.70m, order.Total);
    }

    [Fact]
    public async Task Delivery_without_address_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/orders", NewOrder(address: null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = problem.GetProperty("errors").EnumerateObject().Select(p => p.Name.ToLowerInvariant());
        Assert.Contains("address", errors);
    }

    [Fact]
    public async Task Unknown_product_returns_422()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/orders", NewOrder(items: [(999, 1)]));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Gateway_failure_keeps_order_and_allows_retry()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        factory.Gateway.FailNextCreateWith = new GatewayException(GatewayErrorKind.Unavailable, "fora do ar", 503);

        var order = await CreateOrderAsync(client);

        Assert.Equal(OrderStatus.PaymentFailed, order.Status);
        Assert.Equal(PaymentStatus.Failed, order.CurrentPayment!.Status);
        Assert.Null(order.CurrentPayment.GatewayId);
        Assert.True(order.CanRetryPayment);

        var retry = await client.PostAsync($"/api/orders/{order.Id}/payments", null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var retried = await retry.Content.ReadFromJsonAsync<OrderResponse>(BurgerPixApiFactory.Json);

        Assert.Equal(OrderStatus.AwaitingPayment, retried!.Status);
        Assert.Equal(PaymentStatus.Pending, retried.CurrentPayment!.Status);
        Assert.Equal(2, retried.Payments.Count);
    }

    [Fact]
    public async Task Operator_approval_pays_order_and_cannot_be_repeated()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var operatorClient = await factory.CreateOperatorClientAsync();
        var order = await CreateOrderAsync(client);
        var paymentId = order.CurrentPayment!.Id;

        var approve = await operatorClient.PostAsJsonAsync($"/api/operator/payments/{paymentId}/simulate", new { action = "approve" });
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        var payment = await approve.Content.ReadFromJsonAsync<PaymentResponse>(BurgerPixApiFactory.Json);
        Assert.Equal(PaymentStatus.Approved, payment!.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Contains(payment.Events, e => e.ToStatus == PaymentStatus.Approved && e.Source == PaymentEventSource.Simulation);

        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.Paid, updated!.Status);
        Assert.False(updated.CanCancel);

        var again = await operatorClient.PostAsJsonAsync($"/api/operator/payments/{paymentId}/simulate", new { action = "decline" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Operator_decline_allows_new_pix()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var operatorClient = await factory.CreateOperatorClientAsync();
        var order = await CreateOrderAsync(client);

        await operatorClient.PostAsJsonAsync($"/api/operator/payments/{order.CurrentPayment!.Id}/simulate", new { action = "decline" });

        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.PaymentFailed, updated!.Status);
        Assert.True(updated.CanRetryPayment);
    }

    [Fact]
    public async Task Cancel_pending_order_cancels_charge_in_gateway()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await CreateOrderAsync(client);

        var response = await client.PostAsync($"/api/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.Content.ReadFromJsonAsync<OrderResponse>(BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.Cancelled, cancelled!.Status);
        Assert.Equal(PaymentStatus.Cancelled, cancelled.CurrentPayment!.Status);
        Assert.Contains(factory.Gateway.Actions, a => a.GatewayId == order.CurrentPayment!.GatewayId && a.Action == GatewayAction.Cancel);
    }

    [Fact]
    public async Task Users_cannot_see_each_others_orders()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var intruder = await factory.CreateAuthenticatedClientAsync();
        var order = await CreateOrderAsync(owner);

        var response = await intruder.GetAsync($"/api/orders/{order.Id}");
        var payment = await intruder.GetAsync($"/api/payments/{order.CurrentPayment!.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, payment.StatusCode);
    }

    [Fact]
    public async Task History_lists_only_my_orders_newest_first()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var first = await CreateOrderAsync(client);
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var second = await CreateOrderAsync(client);

        var history = await client.GetFromJsonAsync<PagedResponse<OrderSummaryResponse>>("/api/orders", BurgerPixApiFactory.Json);

        Assert.Equal(2, history!.TotalItems);
        Assert.Equal(second.Id, history.Items[0].Id);
        Assert.Equal(first.Id, history.Items[1].Id);
        Assert.Equal(PaymentStatus.Pending, history.Items[0].PaymentStatus);
        Assert.Equal(3, history.Items[0].ItemsCount);
    }

    [Fact]
    public async Task Overdue_pix_is_expired_by_the_job()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await CreateOrderAsync(client);

        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        try
        {
            using var scope = factory.Services.CreateScope();
            var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
            Assert.True(await payments.ExpireOverduePaymentsAsync(CancellationToken.None) >= 1);
        }
        finally
        {
            // Volta o relógio: tokens emitidos "no futuro" seriam recusados pela validação do JWT.
            factory.Clock.Advance(TimeSpan.FromMinutes(-16));
        }

        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.PaymentFailed, updated!.Status);
        Assert.Equal(PaymentStatus.Expired, updated.CurrentPayment!.Status);
        Assert.True(updated.CanRetryPayment);
    }
}

public class PermissionTests(BurgerPixApiFactory factory) : IClassFixture<BurgerPixApiFactory>
{
    private static async Task<OrderResponse> CreateOrderAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            items = new[] { new { productId = 1, quantity = 1 } },
            customerName = "Cliente",
            customerPhone = "15999990000",
            deliveryType = "pickup",
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderResponse>(BurgerPixApiFactory.Json))!;
    }

    [Fact]
    public async Task Operator_account_is_created_from_configuration()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = BurgerPixApiFactory.OperatorEmail, password = BurgerPixApiFactory.OperatorPassword });

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(BurgerPixApiFactory.Json);
        Assert.Equal(UserRole.Operator, auth!.User.Role);
    }

    [Fact]
    public async Task Customer_cannot_approve_payments()
    {
        var customer = await factory.CreateAuthenticatedClientAsync();
        var order = await CreateOrderAsync(customer);

        var list = await customer.GetAsync("/api/operator/payments");
        var simulate = await customer.PostAsJsonAsync($"/api/operator/payments/{order.CurrentPayment!.Id}/simulate", new { action = "approve" });

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, simulate.StatusCode);
        Assert.Equal("application/problem+json", simulate.Content.Headers.ContentType?.MediaType);

        var unchanged = await customer.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.AwaitingPayment, unchanged!.Status);
    }

    [Fact]
    public async Task Operator_panel_requires_login()
    {
        var response = await factory.CreateClient().GetAsync("/api/operator/payments");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Operator_sees_pending_payments_from_all_customers()
    {
        var ana = await factory.CreateAuthenticatedClientAsync();
        var bruno = await factory.CreateAuthenticatedClientAsync();
        var anaOrder = await CreateOrderAsync(ana);
        var brunoOrder = await CreateOrderAsync(bruno);
        var operatorClient = await factory.CreateOperatorClientAsync();

        var pending = await operatorClient.GetFromJsonAsync<List<OperatorPaymentResponse>>("/api/operator/payments?status=pending", BurgerPixApiFactory.Json);

        Assert.Contains(pending!, p => p.Id == anaOrder.CurrentPayment!.Id && p.OrderCode == anaOrder.Code);
        Assert.Contains(pending!, p => p.Id == brunoOrder.CurrentPayment!.Id);
        Assert.All(pending!, p => Assert.Equal(PaymentStatus.Pending, p.Status));
    }

    [Fact]
    public async Task Operator_can_query_the_gateway()
    {
        var customer = await factory.CreateAuthenticatedClientAsync();
        var order = await CreateOrderAsync(customer);
        var operatorClient = await factory.CreateOperatorClientAsync();

        var response = await operatorClient.PostAsync($"/api/operator/payments/{order.CurrentPayment!.Id}/sync", null);
        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>(BurgerPixApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PaymentStatus.Pending, payment!.Status);
    }
}

public class WebhookTests(BurgerPixApiFactory factory) : IClassFixture<BurgerPixApiFactory>
{
    private static HttpRequestMessage SignedRequest(string json, string? secret = BurgerPixApiFactory.WebhookSecret)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/juntosefaz")
        {
            Content = new ByteArrayContent(body) { Headers = { ContentType = new("application/json") } },
        };
        if (secret is not null)
        {
            request.Headers.Add(WebhookSignature.HeaderName, WebhookSignature.Compute(secret, body));
        }

        return request;
    }

    private async Task<OrderResponse> CreatePendingOrderAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            items = new[] { new { productId = 1, quantity = 1 } },
            customerName = "João",
            customerPhone = "15999990000",
            deliveryType = "pickup",
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderResponse>(BurgerPixApiFactory.Json))!;
    }

    [Fact]
    public async Task Signed_webhook_approves_payment_and_is_idempotent()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await CreatePendingOrderAsync(client);
        var json = $$"""{"id":"{{order.CurrentPayment!.GatewayId}}","type":"pix","status":"approved"}""";
        var anonymous = factory.CreateClient();

        var first = await anonymous.SendAsync(SignedRequest(json));
        var firstAck = await first.Content.ReadFromJsonAsync<WebhookAckResponse>();
        var second = await anonymous.SendAsync(SignedRequest(json));
        var secondAck = await second.Content.ReadFromJsonAsync<WebhookAckResponse>();

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("processed", firstAck!.Result);
        Assert.Equal("duplicate", secondAck!.Result);

        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.Paid, updated!.Status);
        Assert.Contains(updated.CurrentPayment!.Events, e => e.Source == PaymentEventSource.Webhook);
    }

    [Fact]
    public async Task Late_decline_after_approval_is_ignored()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var order = await CreatePendingOrderAsync(client);
        var gatewayId = order.CurrentPayment!.GatewayId;
        var anonymous = factory.CreateClient();

        await anonymous.SendAsync(SignedRequest($$"""{"id":"{{gatewayId}}","status":"approved"}"""));
        var late = await anonymous.SendAsync(SignedRequest($$"""{"id":"{{gatewayId}}","status":"declined"}"""));
        var ack = await late.Content.ReadFromJsonAsync<WebhookAckResponse>();

        Assert.Equal("ignored", ack!.Result);
        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", BurgerPixApiFactory.Json);
        Assert.Equal(OrderStatus.Paid, updated!.Status);
    }

    [Fact]
    public async Task Invalid_or_missing_signature_is_rejected()
    {
        var anonymous = factory.CreateClient();
        const string json = """{"id":"pix_qualquer","status":"approved"}""";

        var wrong = await anonymous.SendAsync(SignedRequest(json, secret: "segredo-errado"));
        var missing = await anonymous.SendAsync(SignedRequest(json, secret: null));

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
    }

    [Fact]
    public async Task Unknown_charge_is_acknowledged_but_ignored()
    {
        var response = await factory.CreateClient().SendAsync(SignedRequest("""{"id":"pix_nao_existe","status":"approved"}"""));
        var ack = await response.Content.ReadFromJsonAsync<WebhookAckResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ignored", ack!.Result);
    }
}
