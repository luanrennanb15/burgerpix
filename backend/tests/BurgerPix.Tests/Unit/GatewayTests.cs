using System.Net;
using System.Text;
using System.Text.Json;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Gateway;
using BurgerPix.Api.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace BurgerPix.Tests.Unit;

public class JuntosSeFazGatewayTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return await responder(request);
        }
    }

    private static (JuntosSeFazGateway Gateway, StubHandler Handler) Create(HttpStatusCode status, string body)
    {
        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        }));
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://gateway.test/api/v1/") };
        return (new JuntosSeFazGateway(http, NullLogger<JuntosSeFazGateway>.Instance), handler);
    }

    private static CreatePixChargeCommand Command() => new(
        74.60m, "ref-123", "Pedido BP-TESTE1", "Maria", "maria@teste.com",
        new Dictionary<string, string> { ["order_code"] = "BP-TESTE1" });

    [Fact]
    public async Task Create_pix_posts_expected_json_and_maps_response()
    {
        var (gateway, handler) = Create(HttpStatusCode.Created, """
            {"amount":74.6,"currency":"BRL","reference":"ref-123","method":"pix","id":"pix_abc","type":"pix",
             "status":"pending","environment":"staging","simulated":true,"created_at":"2026-01-01T12:00:00.000Z",
             "pix_code":"SIMULATED_PIX_NOT_PAYABLE_pix_abc"}
            """);

        var charge = await gateway.CreatePixChargeAsync(Command(), CancellationToken.None);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("https://gateway.test/api/v1/pix", handler.LastRequest.RequestUri!.ToString());

        using var json = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(74.60m, json.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("BRL", json.RootElement.GetProperty("currency").GetString());
        Assert.Equal("pix", json.RootElement.GetProperty("method").GetString());
        Assert.Equal("ref-123", json.RootElement.GetProperty("reference").GetString());
        Assert.Equal("BP-TESTE1", json.RootElement.GetProperty("metadata").GetProperty("order_code").GetString());

        Assert.Equal("pix_abc", charge.Id);
        Assert.Equal(PaymentStatus.Pending, charge.Status);
        Assert.Equal("SIMULATED_PIX_NOT_PAYABLE_pix_abc", charge.PixCode);
        Assert.True(charge.Simulated);
    }

    [Fact]
    public async Task Action_calls_action_endpoint()
    {
        var (gateway, handler) = Create(HttpStatusCode.OK, """{"id":"pix_abc","type":"pix","status":"approved"}""");

        var charge = await gateway.ExecuteActionAsync("pix_abc", GatewayAction.Approve, "teste", CancellationToken.None);

        Assert.Equal("https://gateway.test/api/v1/pix/pix_abc/approve", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal(PaymentStatus.Approved, charge.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"invalid_token"}""", GatewayErrorKind.Authentication)]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"error":"invalid_amount"}""", GatewayErrorKind.InvalidRequest)]
    [InlineData(HttpStatusCode.TooManyRequests, "Too many requests", GatewayErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"error":"sandbox_unavailable"}""", GatewayErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"request_error"}""", GatewayErrorKind.Unavailable)]
    public async Task Error_responses_become_typed_exceptions(HttpStatusCode status, string body, GatewayErrorKind expected)
    {
        var (gateway, _) = Create(status, body);

        var ex = await Assert.ThrowsAsync<GatewayException>(() => gateway.CreatePixChargeAsync(Command(), CancellationToken.None));

        Assert.Equal(expected, ex.Kind);
        Assert.Equal((int)status, ex.HttpStatus);
    }

    [Fact]
    public async Task Timeout_becomes_timeout_exception()
    {
        var handler = new StubHandler(_ => throw new TaskCanceledException("timeout", new TimeoutException()));
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://gateway.test/api/v1/") };
        var gateway = new JuntosSeFazGateway(http, NullLogger<JuntosSeFazGateway>.Instance);

        var ex = await Assert.ThrowsAsync<GatewayException>(() => gateway.GetChargeAsync("pix_abc", CancellationToken.None));

        Assert.Equal(GatewayErrorKind.Timeout, ex.Kind);
    }

    [Theory]
    [InlineData("approved", PaymentStatus.Approved)]
    [InlineData("confirmed", PaymentStatus.Approved)]
    [InlineData("declined", PaymentStatus.Declined)]
    [InlineData("EXPIRED", PaymentStatus.Expired)]
    [InlineData("canceled", PaymentStatus.Cancelled)]
    [InlineData("updated", null)]
    [InlineData(null, null)]
    public void Status_mapper(string? raw, PaymentStatus? expected) =>
        Assert.Equal(expected, GatewayStatusMapper.Map(raw));
}

public class WebhookSignatureTests
{
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("""{"id":"pix_abc","status":"approved"}""");

    [Fact]
    public void Valid_signature_is_accepted()
    {
        var signature = WebhookSignature.Compute("segredo", Body);
        Assert.StartsWith("sha256=", signature);
        Assert.True(WebhookSignature.IsValid("segredo", Body, signature));
    }

    [Fact]
    public void Wrong_secret_or_tampered_body_is_rejected()
    {
        var signature = WebhookSignature.Compute("segredo", Body);
        var tampered = Encoding.UTF8.GetBytes("""{"id":"pix_abc","status":"declined"}""");

        Assert.False(WebhookSignature.IsValid("outro", Body, signature));
        Assert.False(WebhookSignature.IsValid("segredo", tampered, signature));
        Assert.False(WebhookSignature.IsValid("segredo", Body, null));
        Assert.False(WebhookSignature.IsValid("segredo", Body, "sha256=123"));
    }
}

public class ConnectionStringHelperTests
{
    [Fact]
    public void Converts_database_url_to_npgsql_format()
    {
        var cs = ConnectionStringHelper.FromDatabaseUrl("postgres://user:p%40ss@db.example.com:6543/burgerpix");

        Assert.Equal("Host=db.example.com;Port=6543;Database=burgerpix;Username=user;Password=p@ss;SSL Mode=Prefer", cs);
    }

    [Fact]
    public void Local_database_url_disables_ssl()
    {
        var cs = ConnectionStringHelper.FromDatabaseUrl("postgresql://burgerpix:burgerpix@localhost/burgerpix");

        Assert.Contains("Port=5432", cs);
        Assert.Contains("SSL Mode=Disable", cs);
    }
}
