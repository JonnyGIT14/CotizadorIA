using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using System.Text.Json;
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
                UsuarioId = 1,
                NombreCliente = "Cliente de prueba",
                Cliente = new Cliente { Nombre = "Cliente de prueba" },
                Detalles =
                [
                    new CotizacionDetalle
                    {
                        CodigoCatalogo = "SKU-1",
                        Cantidad = 1000,
                        PrecioNetoUnitario = 10
                    },
                    new CotizacionDetalle
                    {
                        CodigoCatalogo = "SKU-2",
                        Cantidad = 1,
                        PrecioNetoUnitario = 1000
                    }
                ]
            });
            db.Usuarios.Add(new Usuario { Id = 1, Nombre = "Vendedor", Email = "test@example.test", Password = "hash", Activo = true });
            db.Clientes.Add(new Cliente { Id = 77, Nombre = "Cliente asistido", FactorGeneral = 0.55m });
            db.Clientes.Add(new Cliente { Id = 78, Nombre = "Cliente alternativo", FactorGeneral = 0.55m });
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
            var familiaActiva = new FamiliaProducto { Nombre = "Familia de precios" };
            var subfamiliaActiva = new SubfamiliaProducto { Nombre = "Subfamilia de precios", Familia = familiaActiva };
            db.Productos.AddRange(
                new Producto { Id = 90, CodigoCatalogo = "MAX-1", Descripcion = "Manguera A", Unidad = "PZA", PrecioLista = 250m, Subfamilia = subfamiliaActiva },
                new Producto { Id = 91, CodigoCatalogo = "MAX-2", Descripcion = "Manguera B", Unidad = "PZA", PrecioLista = 250m, Subfamilia = subfamiliaActiva },
                new Producto { Id = 92, CodigoCatalogo = "MAX-3", Descripcion = "Otro producto", Unidad = "PZA", PrecioLista = 300m, Subfamilia = subfamiliaActiva },
                new Producto
                {
                    Id = 93, CodigoCatalogo = "MAX-INACTIVO", Descripcion = "Manguera inactiva", Unidad = "PZA", PrecioLista = 9999m,
                    Subfamilia = new SubfamiliaProducto { Nombre = "Inactiva", Activa = false, Familia = familiaActiva }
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

        var interpretedConversation = await client.PostAsJsonAsync("/Asistente/InterpretarCotizacion",
            new { mensaje = "cotiza 2 SKU-88 para Cliente asistido", campoPendiente = "general" });
        Assert.Equal(HttpStatusCode.OK, interpretedConversation.StatusCode);
        var interpretedData = await interpretedConversation.Content.ReadFromJsonAsync<DatosConversacionCotizacion>();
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

        client.DefaultRequestHeaders.Add("X-Test-Role", "Ejecutivo Comercial");
        var dashboard = await client.GetAsync("/Dashboard/Asistente");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var assistantHtml = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains("commercial-assistant.js", assistantHtml);
        Assert.Contains("data-prepare-url=\"/Cotizacion/PrepararAsistida\"", assistantHtml);
        client.DefaultRequestHeaders.Remove("X-Test-Role");

        var interpreted = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["mensaje"] = "cotiza 2 SKU-88 para Cliente asistido cultivo Cultivo de prueba"
            }));
        Assert.Equal(HttpStatusCode.OK, interpreted.StatusCode);
        var interpretedHtml = await interpreted.Content.ReadAsStringAsync();
        Assert.Matches("<option(?=[^>]*value=\"77\")(?=[^>]*selected)[^>]*>", interpretedHtml);
        Assert.Matches("<option(?=[^>]*value=\"99\")(?=[^>]*selected)[^>]*>", interpretedHtml);
        Assert.Contains("name=\"Lineas[0].ProductoId\" value=\"88\"", interpretedHtml);
        Assert.Contains("name=\"Lineas[0].Cantidad\" value=\"2\"", interpretedHtml);
        Assert.Contains("Revisa y corrige todos los datos", interpretedHtml);

        var legacyConversation = await client.PostAsync("/Cotizacion/Conversar", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["mensaje"] = "cotiza 2 SKU-88 para Cliente asistido cultivo Cultivo de prueba"
            }));
        Assert.Equal(HttpStatusCode.OK, legacyConversation.StatusCode);
        Assert.Contains("name=\"Lineas[0].ProductoId\" value=\"88\"",
            await legacyConversation.Content.ReadAsStringAsync());

        var noQuantity = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["mensaje"] = "cotiza SKU-88 sin cantidad para Cliente asistido"
            }));
        var noQuantityHtml = WebUtility.HtmlDecode(await noQuantity.Content.ReadAsStringAsync());
        Assert.Contains("cantidad válida", noQuantityHtml);
        Assert.DoesNotContain("name=\"Lineas[0].ProductoId\"", noQuantityHtml);

        var unknown = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["mensaje"] = "cotiza 2 SKU-NOEXISTE para Cliente asistido"
            }));
        var unknownHtml = await unknown.Content.ReadAsStringAsync();
        Assert.Contains("SKU-NOEXISTE", unknownHtml);
        Assert.DoesNotContain("name=\"Lineas[0].ProductoId\"", unknownHtml);

        var ambiguous = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["mensaje"] = "cotiza 2 SKU-88 para Cliente" }));
        var ambiguousHtml = WebUtility.HtmlDecode(await ambiguous.Content.ReadAsStringAsync());
        Assert.Contains("No se encontró una coincidencia única para «Cliente»", ambiguousHtml);
        Assert.DoesNotMatch("<option(?=[^>]*value=\"7[78]\")(?=[^>]*selected)[^>]*>", ambiguousHtml);

        var invalidQuantity = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["mensaje"] = "cotiza cantidad invalida SKU-88" }));
        var invalidQuantityHtml = WebUtility.HtmlDecode(await invalidQuantity.Content.ReadAsStringAsync());
        Assert.Contains("cantidad válida", invalidQuantityHtml);
        Assert.DoesNotContain("name=\"Lineas[0].ProductoId\"", invalidQuantityHtml);

        var malformedDraft = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["mensaje"] = "respuesta malformada" }));
        Assert.Contains("Completa la cotización manualmente",
            WebUtility.HtmlDecode(await malformedDraft.Content.ReadAsStringAsync()));

        using (var noTokenClient = new HttpClient { BaseAddress = new Uri(address) })
        {
            var noToken = await noTokenClient.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
                new Dictionary<string, string> { ["mensaje"] = "cotiza SKU-88" }));
            Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        }

        var offlineDraft = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["mensaje"] = "simular falla" }));
        Assert.Contains("Completa la cotización manualmente",
            WebUtility.HtmlDecode(await offlineDraft.Content.ReadAsStringAsync()));
        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Cotizaciones.CountAsync());
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Cotizaciones.Add(new Cotizacion
            {
                Id = 43, Folio = "TEST-43", ClienteId = 77, NombreCliente = "Cliente asistido",
                UsuarioId = 2, FechaCreacion = DateTime.UtcNow.AddDays(1), Total = 100, Moneda = "MXN"
            });
            await db.SaveChangesAsync();
        }

        var recentResponse = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "ultima cotizacion" });
        using (var recent = await recentResponse.Content.ReadFromJsonAsync<JsonDocument>())
        {
            var root = recent!.RootElement;
            Assert.Equal(43, root.GetProperty("contextoCotizacionId").GetInt32());
            var quote = Assert.Single(root.GetProperty("cotizaciones").EnumerateArray());
            Assert.Equal("TEST-43", quote.GetProperty("folio").GetString());
            Assert.Equal("MXN", quote.GetProperty("moneda").GetString());
            Assert.Equal("/Cotizacion/Details?id=43", quote.GetProperty("url").GetString());
        }
        var ownResponse = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "mi ultima cotizacion" });
        using (var own = await ownResponse.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Equal(42, own!.RootElement.GetProperty("contextoCotizacionId").GetInt32());
        }
        var contextResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "cliente anterior", contextoCotizacionId = 42 });
        using (var context = await contextResponse.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Equal("Cliente de prueba", Assert.Single(context!.RootElement.GetProperty("cotizaciones").EnumerateArray()).GetProperty("cliente").GetString());
        }
        var missingContext = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "cliente anterior" });
        using (var missing = await missingContext.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("folio", missing!.RootElement.GetProperty("mensaje").GetString());
        }
        var filteredCount = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "contar Cliente asistido" });
        using (var count = await filteredCount.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("1", count!.RootElement.GetProperty("mensaje").GetString());
        }
        var dateResponse = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "cotizaciones del año pasado" });
        using (var date = await dateResponse.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("filtros por fecha", date!.RootElement.GetProperty("mensaje").GetString());
        }
        var calculation = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "Divide 100 entre 5" });
        using (var result = await calculation.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("100 / 5: 20", result!.RootElement.GetProperty("mensaje").GetString());
        }
        var irrigation = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "¿Cuántas líneas de tubo necesito para 100 metros con separación de 2 metros?" });
        JsonElement irrigationContext;
        using (var result = await irrigation.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("líneas paralelas o tramos", result!.RootElement.GetProperty("mensaje").GetString());
            irrigationContext = result.RootElement.GetProperty("contextoCalculo").Clone();
        }
        var irrigationFollowup = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "son paralelas", contextoCalculo = irrigationContext });
        JsonElement proposedContext;
        using (var result = await irrigationFollowup.Content.ReadFromJsonAsync<JsonDocument>())
        {
            var prompt = result!.RootElement.GetProperty("mensaje").GetString();
            Assert.Contains("ancho de 100 m", prompt);
            Assert.Contains("línea en cada extremo", prompt);
            Assert.Contains("¿Confirmas", prompt);
            proposedContext = result.RootElement.GetProperty("contextoCalculo").Clone();
        }
        var reject = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "no", contextoCalculo = proposedContext });
        using (var result = await reject.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("corregir", result!.RootElement.GetProperty("mensaje").GetString());
            Assert.Equal(JsonValueKind.Null, result.RootElement.GetProperty("contextoCalculo").GetProperty("propuesta").ValueKind);
        }
        var confirmedIrrigation = await client.PostAsJsonAsync("/Asistente/Consultar", new { mensaje = "sí", contextoCalculo = proposedContext });
        using (var result = await confirmedIrrigation.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("Estimación: 51 líneas", result!.RootElement.GetProperty("mensaje").GetString());
            Assert.False(result.RootElement.TryGetProperty("contextoCalculo", out _));
        }
        var sections = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "Necesito tramos para cubrir 105 m; cada tramo de tubo mide 6 m" });
        JsonElement sectionsContext;
        using (var result = await sections.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("¿Confirmas", result!.RootElement.GetProperty("mensaje").GetString());
            sectionsContext = result.RootElement.GetProperty("contextoCalculo").Clone();
        }
        var confirmedSections = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "confirmo", contextoCalculo = sectionsContext });
        using (var result = await confirmedSections.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Contains("Estimación: 18 tramos", result!.RootElement.GetProperty("mensaje").GetString());
        }
        var changedSubject = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "precio SKU-88", contextoCalculo = irrigationContext });
        using (var result = await changedSubject.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Equal("precio", result!.RootElement.GetProperty("tipo").GetString());
            Assert.False(result.RootElement.TryGetProperty("contextoCalculo", out _));
        }
        var invalidCalculationContext = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "sí", contextoCalculo = new { mensajes = new[] { "dato" }, propuesta = new { tipo = "paralelas", longitudMetros = 100, separacionMetros = 0 } } });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCalculationContext.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Cotizaciones.Remove(await db.Cotizaciones.SingleAsync(x => x.Id == 43));
            await db.SaveChangesAsync();
        }

        var priceResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "precio SKU-88" });
        Assert.Equal(HttpStatusCode.OK, priceResponse.StatusCode);
        var priceJson = await priceResponse.Content.ReadAsStringAsync();
        Assert.Contains("SKU-88", priceJson);
        Assert.Contains("100", priceJson);
        Assert.DoesNotContain("SKU-88-INACTIVO", priceJson);

        var maximumResponse = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "dime cual es el precio mas caro de todos los productos que tenemos?" });
        Assert.Equal(HttpStatusCode.OK, maximumResponse.StatusCode);
        using (var maximum = await maximumResponse.Content.ReadFromJsonAsync<JsonDocument>())
        {
            var result = maximum!.RootElement;
            Assert.Contains("precio de lista más alto", result.GetProperty("mensaje").GetString());
            var products = result.GetProperty("productos").EnumerateArray().ToArray();
            Assert.Single(products);
            Assert.Equal("MAX-3", products[0].GetProperty("sku").GetString());
            Assert.Equal(300m, products[0].GetProperty("precioLista").GetDecimal());
        }

        var filteredMaximum = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "¿Cuál es la manguera más cara?" });
        using (var filtered = await filteredMaximum.Content.ReadFromJsonAsync<JsonDocument>())
        {
            var products = filtered!.RootElement.GetProperty("productos").EnumerateArray().ToArray();
            Assert.Equal(2, products.Length);
            Assert.All(products, product => Assert.Equal(250m, product.GetProperty("precioLista").GetDecimal()));
            Assert.Equal(new[] { "MAX-1", "MAX-2" }, products.Select(product => product.GetProperty("sku").GetString()));
        }

        var inventedFilter = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "filtro inventado" });
        using (var invalid = await inventedFilter.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Equal("informacion", invalid!.RootElement.GetProperty("tipo").GetString());
            Assert.Contains("Indica el SKU", invalid.RootElement.GetProperty("mensaje").GetString());
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var subfamilia = (await db.Productos.Include(x => x.Subfamilia).SingleAsync(x => x.Id == 90)).Subfamilia;
            for (var i = 0; i < 9; i++)
            {
                db.Productos.Add(new Producto
                {
                    CodigoCatalogo = $"TIE-{i}", Descripcion = "Manguera adicional", Unidad = "PZA",
                    PrecioLista = 250m, Subfamilia = subfamilia
                });
            }
            await db.SaveChangesAsync();
        }
        var manyTies = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "¿Cuál es la manguera más cara?" });
        using (var tied = await manyTies.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Equal(10, tied!.RootElement.GetProperty("productos").GetArrayLength());
            Assert.Contains("más de 10 productos", tied.RootElement.GetProperty("mensaje").GetString());
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            foreach (var producto in await db.Productos.Where(x => x.Activo).ToListAsync())
            {
                producto.Activo = false;
            }
            await db.SaveChangesAsync();
        }
        var emptyMaximum = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "dime cual es el precio mas caro de todos los productos que tenemos?" });
        using (var empty = await emptyMaximum.Content.ReadFromJsonAsync<JsonDocument>())
        {
            Assert.Empty(empty!.RootElement.GetProperty("productos").EnumerateArray());
            Assert.Contains("No encontré productos activos", empty.RootElement.GetProperty("mensaje").GetString());
        }
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Productos.SingleAsync(x => x.Id == 88)).Activo = true;
            await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Add("X-Test-Role", "SinPermiso");
        var forbiddenPrice = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "precio SKU-88" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenPrice.StatusCode);
        var forbiddenQuotes = await client.PostAsJsonAsync("/Asistente/Consultar",
            new { mensaje = "ultima cotizacion" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenQuotes.StatusCode);
        var forbiddenDraft = await client.PostAsync("/Cotizacion/PrepararAsistida", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["mensaje"] = "cotiza SKU-88" }));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDraft.StatusCode);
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
        Assert.Equal(10m, chatAssistant.Lineas.Single(x => x.Codigo == "SKU-1").PrecioNetoUnitario);
        Assert.Equal(1000m, chatAssistant.Lineas.Single(x => x.Codigo == "SKU-2").PrecioNetoUnitario);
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

            if (body.Contains("Extrae datos para un c"))
            {
                using var calculationRequest = JsonDocument.Parse(body);
                var previous = calculationRequest.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!;
                var sections = previous.Contains("Necesito tramos");
                var calculationData = JsonSerializer.Serialize(new
                {
                    tipo = sections ? "tramos" : previous.Contains("son paralelas") ? "paralelas" : (string?)null,
                    longitud = sections ? "105 m" : "100 metros",
                    separacion = sections ? "6 m" : "2 metros"
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { message = new { content = calculationData } })
                };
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

            if (body.Contains("Extrae solo datos"))
            {
                if (body.Contains("respuesta malformada"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new { message = new { content = "{ invalido" } })
                    };
                }

                var sku = body.Contains("SKU-NOEXISTE") ? "SKU-NOEXISTE" : "SKU-88";
                var cantidad = body.Contains("sin cantidad") ? (decimal?)null :
                    body.Contains("cantidad invalida") ? -1m : 2m;
                var draft = JsonSerializer.Serialize(new
                {
                    cliente = body.Contains("para Cliente\"") ? "Cliente" : "Cliente asistido",
                    cultivo = body.Contains("Cultivo de prueba") ? "Cultivo de prueba" : null,
                    productos = new[] { new { sku, descripcion = (string?)null, cantidad } }
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { message = new { content = draft } })
                };
            }

            using var requestJson = JsonDocument.Parse(body);
            var message = requestJson.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            if (message == "Divide 100 entre 5" || message!.StartsWith("¿Cuántas líneas")
                || message == "son paralelas" || message.StartsWith("Necesito tramos"))
            {
                var calculationIntent = JsonSerializer.Serialize(new
                {
                    tipo = "calculo",
                    expresion = message == "Divide 100 entre 5" ? "100 / 5" : "(100/2)+1"
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { message = new { content = calculationIntent } })
                };
            }
            if (message is "ultima cotizacion" or "mi ultima cotizacion" or "cliente anterior"
                or "contar Cliente asistido" or "cotizaciones del año pasado")
            {
                var quoteIntent = JsonSerializer.Serialize(new
                {
                    tipo = "buscar_cotizacion",
                    orden = message.Contains("ultima") ? "reciente" : "lista",
                    soloMias = message.StartsWith("mi "),
                    usaContexto = message == "cliente anterior",
                    operacion = message.StartsWith("contar") ? "contar" : "listar",
                    busqueda = message.StartsWith("contar") ? "Cliente asistido" : ""
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { message = new { content = quoteIntent } })
                };
            }
            var type = message!.Contains("inventario SKU") ? "inventario" :
                message.Contains("más cara") || message.Contains("mas caro") || message == "filtro inventado" ? "precio_maximo" : "precio";
            var search = message == "filtro inventado" ? "fantasma" :
                message.Contains("manguera") ? "manguera" : type == "precio_maximo" ? "" : "SKU-88";
            var content = JsonSerializer.Serialize(new { tipo = type, busqueda = search });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content } })
            };
        }

    }

    [Theory]
    [InlineData("120 / 4", "Calcula 120 / 4", true, 30)]
    [InlineData("100 / 5", "Divide 100 entre 5", true, 20)]
    [InlineData("(2 + 3) * 4", "Calcula (2 + 3) * 4", true, 20)]
    [InlineData("1 / 2", "Calcula 1201 / 2", false, 0)]
    [InlineData("100 / 5", "Calcula 100 / 5 + 2", false, 0)]
    [InlineData("100 / 0", "Calcula 100 / 0", false, 0)]
    [InlineData("100 / 5", "Tengo 100 metros y 5 líneas", false, 0)]
    public void Calculadora_SoloResuelveOperacionesExplicitas(string expresion, string mensaje, bool esperado, int resultado)
    {
        Assert.Equal(esperado, CalculadoraAsistente.IntentarCalcular(expresion, mensaje, out var actual));
        if (esperado) Assert.Equal((decimal)resultado, actual);
    }

    private sealed class TestChatAssistant : IQuotationChatAssistant
    {
        public string? Message { get; private set; }
        public string? Cliente { get; private set; }
        public IReadOnlyList<QuotationAnalysisLine> Lineas { get; private set; } = [];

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
            Lineas = context.Lineas;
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

    [Fact]
    public async Task ChatAsync_IncluyePreciosYCalculaMayorPrecioUnitarioSinUsarCantidad()
    {
        string? prompt = null;
        using var client = new HttpClient(new ChatHandler(async request =>
        {
            using var json = await request.Content!.ReadFromJsonAsync<JsonDocument>();
            prompt = json!.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content = "Respuesta" } })
            };
        }));
        var assistant = new OllamaQuotationAssistant(
            client,
            Options.Create(new OllamaOptions()),
            NullLogger<OllamaQuotationAssistant>.Instance);

        await assistant.ChatAsync(
            new QuotationChatRequest { Message = "¿Cuál es el más caro?" },
            new QuotationAnalysisRequest
            {
                Moneda = "USD",
                Lineas =
                [
                    new QuotationAnalysisLine { Codigo = "A", Descripcion = "Uno", Cantidad = 1000, PrecioNetoUnitario = 10 },
                    new QuotationAnalysisLine { Codigo = "B", Descripcion = "Dos", Cantidad = 1, PrecioNetoUnitario = 1000 },
                    new QuotationAnalysisLine { Codigo = "C", Descripcion = "Tres", Cantidad = 1, PrecioNetoUnitario = 1000 }
                ]
            },
            CancellationToken.None);

        Assert.Contains("Precio neto por unidad: 10 USD", prompt);
        Assert.Contains("Precio neto por unidad: 1000 USD", prompt);
        Assert.Contains("Producto(s) con mayor precio neto por unidad: B - Dos; C - Tres", prompt);
    }

    [Fact]
    public async Task ChatAsync_NoDeterminaElPrecioMaximoCuandoFaltanPrecios()
    {
        string? prompt = null;
        using var client = new HttpClient(new ChatHandler(async request =>
        {
            using var json = await request.Content!.ReadFromJsonAsync<JsonDocument>();
            prompt = json!.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content = "Respuesta" } })
            };
        }));
        var assistant = new OllamaQuotationAssistant(
            client,
            Options.Create(new OllamaOptions()),
            NullLogger<OllamaQuotationAssistant>.Instance);

        await assistant.ChatAsync(
            new QuotationChatRequest { Message = "¿Cuál es el más caro?" },
            new QuotationAnalysisRequest
            {
                Lineas =
                [
                    new QuotationAnalysisLine { Codigo = "A", PrecioNetoUnitario = 10 },
                    new QuotationAnalysisLine { Codigo = "B" }
                ]
            },
            CancellationToken.None);

        Assert.Contains("Precio neto por unidad: No disponible", prompt);
        Assert.Contains("Producto(s) con mayor precio neto por unidad: No se puede determinar", prompt);
    }

    private sealed class ChatHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request);
    }
}
