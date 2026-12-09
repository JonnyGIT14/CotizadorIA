using System.Text;
using CotizadorIA.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;

namespace CotizadorIA.Tests;

public class NavigationReturnUrlFilterTests
{
    [Fact]
    public async Task Post_RedirectsToValidLocalReturnUrl()
    {
        var result = await ExecuteFilterAsync("/Cotizacion/Index?sku=SKU-1");

        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/Cotizacion/Index?sku=SKU-1", redirect.Url);
    }

    [Fact]
    public async Task Post_IgnoresExternalAndCurrentPageReturnUrls()
    {
        var externalResult = await ExecuteFilterAsync("https://example.org/Cotizacion/Index");
        var currentPageResult = await ExecuteFilterAsync("/Cotizacion/Create");

        Assert.IsType<RedirectToActionResult>(externalResult);
        Assert.IsType<RedirectToActionResult>(currentPageResult);
    }

    [Fact]
    public async Task ContinueNavigation_PreservesReturnUrlAcrossFlowRedirect()
    {
        var result = await ExecuteFilterAsync(
            "/Producto/Index?familia=riego",
            new ContinueNavigationAttribute());

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(redirect.RouteValues);
        Assert.Equal("/Producto/Index?familia=riego", redirect.RouteValues["returnUrl"]);
    }

    [Fact]
    public async Task PreserveNavigationTarget_LeavesActionRedirectUnchanged()
    {
        var result = await ExecuteFilterAsync(
            "/Cotizacion/Index?sku=SKU-1",
            new PreserveNavigationTargetAttribute());

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Cotizacion", redirect.ControllerName);
    }

    private static async Task<IActionResult?> ExecuteFilterAsync(
        string returnUrl,
        object? endpointMetadata = null)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("example.com");
        httpContext.Request.Path = "/Cotizacion/Create";
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";

        var body = $"returnUrl={Uri.EscapeDataString(returnUrl)}";
        var bytes = Encoding.UTF8.GetBytes(body);
        httpContext.Request.Body = new MemoryStream(bytes);
        httpContext.Request.ContentLength = bytes.Length;

        var actionDescriptor = new ControllerActionDescriptor
        {
            ControllerName = "Cotizacion",
            ActionName = "Create",
            RouteValues = new Dictionary<string, string?>
            {
                ["controller"] = "Cotizacion",
                ["action"] = "Create"
            }
        };

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            actionDescriptor,
            new ModelStateDictionary());
        var filters = new List<IFilterMetadata>();
        if (endpointMetadata is IFilterMetadata filterMetadata)
        {
            filters.Add(filterMetadata);
        }

        var actionExecutingContext = new ActionExecutingContext(
            actionContext,
            filters,
            new Dictionary<string, object?>(),
            new object());
        var actionExecutedContext = new ActionExecutedContext(
            actionContext,
            filters,
            new object())
        {
            Result = new RedirectToActionResult("Index", "Cotizacion", null)
        };
        var filter = new NavigationReturnUrlFilter(new UrlHelperFactory());

        await filter.OnActionExecutionAsync(
            actionExecutingContext,
            () => Task.FromResult(actionExecutedContext));

        return actionExecutedContext.Result;
    }
}
