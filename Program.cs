using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using CotizadorIA.Data;
using CotizadorIA.Filters;
using CotizadorIA;
using CotizadorIA.Models;
using CotizadorIA.Services;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddScoped<NavigationReturnUrlFilter>();
builder.Services.AddScoped<LocalizationModelStateFilter>();
builder.Services.AddLocalization();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<NavigationReturnUrlFilter>();
    options.Filters.AddService<LocalizationModelStateFilter>();
})
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider =
            (_, factory) => factory.Create(typeof(SharedResource));
    });

var supportedCultures = new[]
{
    new CultureInfo("es-MX"),
    new CultureInfo("en-US")
};
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("es-MX");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
    options.RequestCultureProviders = new List<IRequestCultureProvider>
    {
        new CookieRequestCultureProvider()
    };
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.EventsType = typeof(CurrentUserCookieEvents);
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

builder.Services.AddScoped<CurrentUserCookieEvents>();
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PasswordHashService>();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.Configure<OllamaOptions>(
    builder.Configuration.GetSection("Ollama"));
builder.Services.AddHttpClient<OllamaQuotationAssistant>();
builder.Services.AddHttpClient<AsistenteComercialInterpreter>();
builder.Services.AddScoped<IQuotationAssistant>(provider =>
    provider.GetRequiredService<OllamaQuotationAssistant>());
builder.Services.AddScoped<IQuotationChatAssistant>(provider =>
    provider.GetRequiredService<OllamaQuotationAssistant>());

builder.Services.AddDbContext<ApplicationDbContext>(options =>
options.UseNpgsql(
    builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<RolData>();
builder.Services.AddScoped<UsuarioData>();
builder.Services.AddCatalogoBackend();
builder.Services.AddHttpClient<FrankfurterExchangeRateService>(client =>
{
    client.BaseAddress = new Uri("https://api.frankfurter.dev/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

if (args.Length > 0 && args[0] == "--import-catalog")
{
    if (args.Length != 3)
    {
        throw new ArgumentException(
            "Uso: dotnet run -- --import-catalog <ruta-prices.json> <ruta-clients.json>");
    }

    await using var importScope = app.Services.CreateAsyncScope();
    var dbContext = importScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();

    var importador = importScope.ServiceProvider.GetRequiredService<CatalogoImportService>();
    var resultado = await importador.ImportarAsync(args[1], args[2]);
    Console.WriteLine(
        $"Importación completada: {resultado.ProductosNuevos} productos nuevos, "
        + $"{resultado.ProductosActualizados} actualizados; "
        + $"{resultado.ClientesNuevos} clientes nuevos, "
        + $"{resultado.ClientesActualizados} actualizados; "
        + $"{resultado.FamiliasNuevas} familias y {resultado.SubfamiliasNuevas} subfamilias nuevas.");
    return;
}

using (var scope = app.Services.CreateScope())
{
    var rolData = scope.ServiceProvider.GetRequiredService<RolData>();
    var usuarioData = scope.ServiceProvider.GetRequiredService<UsuarioData>();

    await rolData.InicializarAsync();
    var contrasenasActualizadas = await usuarioData.HashearContrasenasLegacyAsync();
    if (contrasenasActualizadas > 0)
    {
        app.Logger.LogInformation(
            "Se actualizaron {Count} contraseñas legacy a hashes PBKDF2.",
            contrasenasActualizadas);
    }

}


// Configure the HTTP request pipeline.
app.UseExceptionHandler("/Home/Error");
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Login}/{id?}")
    .WithStaticAssets();


app.Run();
