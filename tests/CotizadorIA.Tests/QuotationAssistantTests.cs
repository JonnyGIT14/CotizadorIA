using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using CotizadorIA.Controllers;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CotizadorIA.Tests;

public class QuotationAssistantTests
{
    [Fact]
    public async Task SolicitudesJson_DeChatYAnalisis_UsanElIdDeCotizacion()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(CotizacionController).Assembly.FullName
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(CotizacionController).Assembly);
        builder.Services.AddLocalization();
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        var databaseName = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped<CotizacionCalculator>();
        builder.Services.AddScoped(_ => new FrankfurterExchangeRateService(new HttpClient()));
        builder.Services.AddScoped<IQuotationAssistant, RuleBasedQuotationAssistant>();
        var chatAssistant = new TestChatAssistant();
        builder.Services.AddSingleton<IQuotationChatAssistant>(chatAssistant);

        await using var app = builder.Build();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Cotizaciones.Add(new Cotizacion
            {
                Id = 42,
                Folio = "TEST-42",
                NombreCliente = "Cliente de prueba",
                Cliente = new Cliente { Nombre = "Cliente de prueba" }
            });
            await db.SaveChangesAsync();
        }
        app.Use(async (context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Role, "Administrador")
            ], "Test"));
            await next();
        });
        app.UseAuthorization();
        app.MapGet("/token", (HttpContext context, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken);
        app.MapControllerRoute("default", "{controller}/{action}");
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };
        var token = await client.GetStringAsync("/token");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token);

        var validChat = await client.PostAsJsonAsync("/Cotizacion/ChatearCotizacion",
            new { cotizacionId = 42, message = "¿De qué trata?" });
        Assert.Equal(HttpStatusCode.OK, validChat.StatusCode);
        Assert.Equal("¿De qué trata?", chatAssistant.Message);
        Assert.Equal("Cliente de prueba", chatAssistant.Cliente);
        var answer = await validChat.Content.ReadFromJsonAsync<QuotationChatResult>();
        Assert.Equal("Resumen de prueba", answer?.Respuesta);

        var unavailableChat = await client.PostAsJsonAsync("/Cotizacion/ChatearCotizacion",
            new { cotizacionId = 42, message = "Simular error" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailableChat.StatusCode);
        Assert.Equal("Asistente Virtual no disponible por el momento",
            await unavailableChat.Content.ReadAsStringAsync());

        var chat = await client.PostAsJsonAsync("/Cotizacion/ChatearCotizacion",
            new { cotizacionId = 999, message = "¿De qué trata?" });
        Assert.Equal(HttpStatusCode.NotFound, chat.StatusCode);

        foreach (var action in new[] { "Analizar", "Analyze" })
        {
            var validAnalysis = await client.PostAsJsonAsync($"/Cotizacion/{action}",
                new { cotizacionId = 42 });
            Assert.Equal(HttpStatusCode.OK, validAnalysis.StatusCode);
            var result = await validAnalysis.Content.ReadFromJsonAsync<QuotationAnalysisResult>();
            Assert.Contains("Cliente de prueba", result!.ResumenComercial);

            var analysis = await client.PostAsJsonAsync($"/Cotizacion/{action}",
                new { cotizacionId = 999 });
            Assert.Equal(HttpStatusCode.NotFound, analysis.StatusCode);
        }

        var draftAnalysis = await client.PostAsJsonAsync("/Cotizacion/Analizar", new
        {
            cliente = "Cliente del borrador",
            lineas = new[] { new { codigo = "SKU-1", descripcion = "Producto", cantidad = 2 } }
        });
        Assert.Equal(HttpStatusCode.OK, draftAnalysis.StatusCode);
        var draftResult = await draftAnalysis.Content.ReadFromJsonAsync<QuotationAnalysisResult>();
        Assert.Contains("Cliente del borrador", draftResult!.ResumenComercial);
        Assert.Contains("1 producto", draftResult.ResumenComercial);

        var invalidChat = await client.PostAsJsonAsync("/Cotizacion/ChatearCotizacion",
            new { cotizacionId = 0, message = "¿De qué trata?" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidChat.StatusCode);
    }

    private sealed class TestChatAssistant : IQuotationChatAssistant
    {
        public string? Message { get; private set; }
        public string? Cliente { get; private set; }

        public Task<string> ChatAsync(
            QuotationChatRequest request,
            QuotationAnalysisRequest context,
            CancellationToken cancellationToken)
        {
            if (request.Message == "Simular error")
            {
                throw new HttpRequestException("Asistente no disponible.");
            }

            Message = request.Message;
            Cliente = context.Cliente;
            return Task.FromResult("Resumen de prueba");
        }
    }

    [Fact]
    public async Task AnalyzeAsync_GeneraResumenYDetectaDuplicados()
    {
        var service = new RuleBasedQuotationAssistant();
        var request = new QuotationAnalysisRequest
        {
            Cliente = "Cliente Norte",
            Zona = "Norte",
            Moneda = "USD",
            Cultivo = "Tomate",
            Lineas =
            [
                new QuotationAnalysisLine
                {
                    Codigo = "SKU-1",
                    Descripcion = "Producto uno",
                    Unidad = "PZA",
                    Cantidad = 1200
                },
                new QuotationAnalysisLine
                {
                    Codigo = "SKU-1",
                    Descripcion = "Producto uno",
                    Unidad = "PZA",
                    Cantidad = 10
                }
            ]
        };

        var result = await service.AnalyzeAsync(
            request,
            CancellationToken.None);

        Assert.Contains("Cliente Norte", result.ResumenComercial);
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("duplicados", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("cantidades considerablemente altas",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AnalyzeAsync_SinObservacionesAgregaRecomendacion()
    {
        var service = new RuleBasedQuotationAssistant();
        var result = await service.AnalyzeAsync(
            new QuotationAnalysisRequest
            {
                Cliente = "Cliente Sur",
                Zona = "Sur",
                Cultivo = "Maiz"
            },
            CancellationToken.None);

        Assert.Contains(result.Recomendaciones,
            x => x.Contains("observaciones comerciales",
                StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("obligatoria incompleta",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AnalyzeAsync_CuandoOllamaEstaDeshabilitadoUsaRespaldoLocal()
    {
        var assistant = new OllamaQuotationAssistant(
            new HttpClient(),
            Options.Create(new OllamaOptions { Enabled = false }),
            NullLogger<OllamaQuotationAssistant>.Instance);

        var result = await assistant.AnalyzeAsync(
            new QuotationAnalysisRequest
            {
                Cliente = "Cliente Local",
                Zona = "Norte"
            },
            CancellationToken.None);

        Assert.Contains("Cliente Local", result.ResumenComercial);
        Assert.NotEmpty(result.Recomendaciones);
    }

    [Fact]
    public async Task ChatAsync_CuandoOllamaEstaDeshabilitadoInformaElProblema()
    {
        var assistant = new OllamaQuotationAssistant(
            new HttpClient(),
            Options.Create(new OllamaOptions { Enabled = false }),
            NullLogger<OllamaQuotationAssistant>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            assistant.ChatAsync(
                new QuotationChatRequest
                {
                    CotizacionId = 1,
                    Message = "¿Qué falta?"
                },
                new QuotationAnalysisRequest
                {
                    CotizacionId = 1,
                    Cliente = "Cliente Local"
                },
                CancellationToken.None));
    }
}
