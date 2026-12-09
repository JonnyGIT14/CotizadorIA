using System.Globalization;
using CotizadorIA;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CotizadorIA.Tests;

public class LocalizationResourceTests
{
    [Theory]
    [InlineData("en-US", "Inicio", "Home")]
    [InlineData("es-MX", "Inicio", "Inicio")]
    public void SharedResource_ResolvesForSupportedCulture(
        string cultureName,
        string key,
        string expected)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .BuildServiceProvider();
        var localizer = services.GetRequiredService<IStringLocalizer<SharedResource>>();
        var previousCulture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            Assert.Equal(expected, localizer[key].Value);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
            services.Dispose();
        }
    }
}
