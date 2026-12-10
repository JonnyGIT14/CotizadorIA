using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using CotizadorIA.Controllers;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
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
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        var databaseName = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped<CotizacionCalculator>();
        builder.Services.AddScoped(_ => new FrankfurterExchangeRateService(new HttpClient(new TestExchangeRateHandler())
        {
            BaseAddress = new Uri("https://example.test/")
        }));
        builder.Services.AddScoped<IQuotationAssistant, RuleBasedQuotationAssistant>();
        var chatAssistant = new TestChatAssistant();
        builder.Services.AddSingleton<IQuotationChatAssistant>(chatAssistant);
        builder.Services.AddSingleton(new AsistenteComercialInterpreter(
            new HttpClient(new TestOllamaHandler()),
            Options.Create(new OllamaOptions())));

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
            db.Usuarios.Add(new Usuario { Id = 1, Nombre = "Vendedor", Email = "test@example.test", Password = "hash", Activo = true });
            db.Clientes.Add(new Cliente { Id = 77, Nombre = "Cliente asistido", FactorGeneral = 0.55m });
            db.Productos.Add(new Producto
            {
                Id = 88,
                CodigoCatalogo = "SKU-88",
                Descripcion = "Producto de prueba",
                Unidad = "PZA",
                PrecioLista = 100m,
                Subfamilia = new SubfamiliaProducto
                {
                    Nombre = "Subfamilia",
                    Familia = new FamiliaProducto { Nombre = "Familia" }
                }
            });
            db.Productos.Add(new Producto
            {
                Id = 89,
                CodigoCatalogo = "SKU-88-INACTIVO",
                Descripcion = "Producto inactivo",
                Unidad = "PZA",
                PrecioLista = 999m,
                Activo = false,
                Subfamilia = new SubfamiliaProducto
                {
                    Nombre = "Otra subfamilia",
                    Familia = new FamiliaProducto { Nombre = "Otra familia" }
                }
            });
            db.Cultivos.Add(new Cultivo
            {
                Id = 99,
                Nombre = "Cultivo de prueba",
                Grupo = new GrupoCultivo { Nombre = "Grupo de prueba" }
            });
            await db.SaveChangesAsync();
        }
        app.UseAuthentication();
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

        var guided = await client.GetAsync("/Cotizacion/Create?asistida=true");
        Assert.Equal(HttpStatusCode.OK, guided.StatusCode);
        Assert.Contains("guided-quote-form", await guided.Content.ReadAsStringAsync());

        var interpreted = await client.PostAsJsonAsync("/Asistente/InterpretarCotizacion",
            new { mensaje = "cotiza 2 SKU-88 para Cliente asistido", campoPendiente = "general" });
        Assert.Equal(HttpStatusCode.OK, interpreted.StatusCode);
        var interpretedData = await interpreted.Content.ReadFromJsonAsync<DatosConversacionCotizacion>();
        Assert.Equal("Cliente asistido", interpretedData!.Cliente);
        Assert.Equal("SKU-88", Assert.Single(interpretedData.Productos!).Busqueda);
        Assert.Equal(2m, interpretedData.Productos![0].Cantidad);

        var invalidContext = await client.PostAsJsonAsync("/Asistente/InterpretarCotizacion",
            new { mensaje = "hola", campoPendiente = "otro" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidContext.StatusCode);
        var unavailableInterpretation = await client.PostAsJsonAsync("/Asistente/InterpretarCotizacion",
            new { mensaje = "simular falla", campoPendiente = "general" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailableInterpretation.StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Role", "SinPermiso");
        var forbiddenConversation = await client.PostAsJsonAsync("/Asistente/InterpretarCotizacion",
            new { mensaje = "Cliente asistido", campoPendiente = "cliente" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenConversation.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Role");

        var priceResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "precio SKU-88" });
        Assert.Equal(HttpStatusCode.OK, priceResponse.StatusCode);
        var priceJson = await priceResponse.Content.ReadAsStringAsync();
        Assert.Contains("SKU-88", priceJson);
        Assert.Contains("100", priceJson);
        Assert.DoesNotContain("SKU-88-INACTIVO", priceJson);

        client.DefaultRequestHeaders.Add("X-Test-Role", "SinPermiso");
        var forbiddenPrice = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "precio SKU-88" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenPrice.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Role");

        var inventoryResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "inventario SKU-88" });
        Assert.Contains("inventario", await inventoryResponse.Content.ReadAsStringAsync());
        var offlineResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "simular falla" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, offlineResponse.StatusCode);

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

        var fields = new Dictionary<string, string>
        {
            ["asistida"] = "true",
            ["vistaPrevia"] = "true",
            ["ClienteId"] = "77",
            ["CultivoId"] = "99",
            ["FechaCotizacion"] = "2026-01-01",
            ["FechaVigencia"] = "2026-12-31",
            ["TipoCambio"] = "20",
            ["PorcentajeDescuento"] = "10",
            ["AplicarIva"] = "true",
            ["ProyectoGrowSphere"] = "false",
            ["Observaciones"] = "Prueba",
            ["Lineas[0].ProductoId"] = "88",
            ["Lineas[0].Cantidad"] = "2"
        };
        var preview = await client.PostAsync("/Cotizacion/Create", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var previewHtml = await preview.Content.ReadAsStringAsync();
        Assert.Contains("Cliente asistido", previewHtml);
        Assert.Contains("SKU-88", previewHtml);
        var revision = Regex.Match(previewHtml, "name=\"revision\" value=\"([^\"]+)\"");
        Assert.True(revision.Success);
        fields.Remove("vistaPrevia");
        var editedFields = new Dictionary<string, string>(fields) { ["editarAsistida"] = "true" };
        var edited = await client.PostAsync("/Cotizacion/Create", new FormUrlEncodedContent(editedFields));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Contains("SKU-88", await edited.Content.ReadAsStringAsync());
        fields["revision"] = "invalid";
        var invalidRevision = await client.PostAsync("/Cotizacion/Create", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, invalidRevision.StatusCode);
        Assert.Contains("confirma nuevamente", await invalidRevision.Content.ReadAsStringAsync());
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(1, await db.Cotizaciones.CountAsync());
            (await db.Productos.SingleAsync(x => x.Id == 88)).PrecioLista = 200m;
            await db.SaveChangesAsync();
        }

        fields["revision"] = WebUtility.HtmlDecode(revision.Groups[1].Value);
        var stale = await client.PostAsync("/Cotizacion/Create", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, stale.StatusCode);
        var staleHtml = await stale.Content.ReadAsStringAsync();
        Assert.Contains("confirma nuevamente", staleHtml);
        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Cotizaciones.CountAsync());
        }

        var newRevision = Regex.Match(staleHtml, "name=\"revision\" value=\"([^\"]+)\"");
        Assert.True(newRevision.Success);
        var previewFields = new Dictionary<string, string>();
        foreach (Match tag in Regex.Matches(staleHtml, "<input\\b[^>]*>"))
        {
            var name = Regex.Match(tag.Value, "name=\"([^\"]+)\"");
            var value = Regex.Match(tag.Value, "value=\"([^\"]*)\"");
            if (name.Success && value.Success)
            {
                previewFields[WebUtility.HtmlDecode(name.Groups[1].Value)] =
                    WebUtility.HtmlDecode(value.Groups[1].Value);
            }
        }
        var confirmed = await client.PostAsync("/Cotizacion/Create", new FormUrlEncodedContent(previewFields));
        Assert.True(confirmed.IsSuccessStatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved = await db.Cotizaciones.SingleAsync(x => x.ClienteId == 77);
            Assert.Equal(229.68m, saved.Total);
        }
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Test-Role"].FirstOrDefault() ?? "Administrador";
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Role, role)
            ], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed class TestExchangeRateHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { date = "2026-01-01", rates = new { MXN = 20m } })
            });
        }
    }

    private sealed class TestOllamaHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (body.Contains("simular falla"))
            {
                throw new HttpRequestException("Ollama no disponible.");
            }

            if (body.Contains("Extrae solamente"))
            {
                var quoteContent = System.Text.Json.JsonSerializer.Serialize(new
                {
                    cliente = "Cliente asistido",
                    productos = new[] { new { busqueda = "SKU-88", cantidad = 2m, accion = "agregar" } }
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { message = new { content = quoteContent } })
                };
            }

            var type = body.Contains("inventario SKU") ? "inventario" : "precio";
            var content = System.Text.Json.JsonSerializer.Serialize(new { tipo = type, busqueda = "SKU-88" });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content } })
            };
        }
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
