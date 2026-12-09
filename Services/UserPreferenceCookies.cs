using Microsoft.AspNetCore.Localization;

namespace CotizadorIA.Services;

public static class UserPreferenceCookies
{
    public const string ThemeCookieName = "CotizadorIA.Theme";
    private static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(365);

    public static string? NormalizeCulture(string? culture)
    {
        return culture?.Trim().ToLowerInvariant() switch
        {
            "es" or "es-mx" => "es-MX",
            "en" or "en-us" => "en-US",
            _ => null
        };
    }

    public static string? NormalizeTheme(string? theme)
    {
        return theme?.Trim().ToLowerInvariant() switch
        {
            "light" => "light",
            "dark" => "dark",
            "system" => "system",
            _ => null
        };
    }

    public static string? ReadCulture(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CookieRequestCultureProvider.DefaultCookieName, out var value))
        {
            return null;
        }

        var parsed = CookieRequestCultureProvider.ParseCookieValue(value);
        if (parsed is null)
        {
            return null;
        }

        return NormalizeCulture(parsed.UICultures.FirstOrDefault().Value);
    }

    public static string? ReadTheme(HttpRequest request)
    {
        return request.Cookies.TryGetValue(ThemeCookieName, out var value)
            ? NormalizeTheme(value)
            : null;
    }

    public static void WriteCulture(HttpResponse response, string culture, bool secure)
    {
        response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            CreateCookieOptions(secure, httpOnly: true));
    }

    public static void WriteTheme(HttpResponse response, string theme, bool secure)
    {
        response.Cookies.Append(
            ThemeCookieName,
            theme,
            CreateCookieOptions(secure, httpOnly: true));
    }

    private static CookieOptions CreateCookieOptions(bool secure, bool httpOnly)
    {
        return new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.Add(CookieLifetime),
            HttpOnly = httpOnly,
            IsEssential = true,
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = secure
        };
    }
}
