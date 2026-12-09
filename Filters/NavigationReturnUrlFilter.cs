using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;

namespace CotizadorIA.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ContinueNavigationAttribute : Attribute, IFilterMetadata
{
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class PreserveNavigationTargetAttribute : Attribute, IFilterMetadata
{
}

public sealed class NavigationReturnUrlFilter : IAsyncActionFilter
{
    public const string ReturnUrlItemKey = "CotizadorIA.Navigation.ReturnUrl";
    private const int MaxReturnUrlLength = 2048;

    private readonly IUrlHelperFactory _urlHelperFactory;

    public NavigationReturnUrlFilter(IUrlHelperFactory urlHelperFactory)
    {
        _urlHelperFactory = urlHelperFactory;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var returnUrl = request.Query["returnUrl"].FirstOrDefault();
        if (HttpMethods.IsPost(request.Method) && request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(context.HttpContext.RequestAborted);
            var formReturnUrl = form["returnUrl"].FirstOrDefault()
                ?? form["ReturnUrl"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(formReturnUrl))
            {
                returnUrl = formReturnUrl;
            }
        }

        returnUrl = ValidarReturnUrl(context, returnUrl);
        if (returnUrl is not null)
        {
            context.HttpContext.Items[ReturnUrlItemKey] = returnUrl;
        }

        var executedContext = await next();
        context.ActionDescriptor.RouteValues.TryGetValue("controller", out var controlador);
        if (!HttpMethods.IsPost(request.Method)
            || returnUrl is null
            || string.Equals(controlador, "Auth", StringComparison.OrdinalIgnoreCase)
            || executedContext.Result is not RedirectToActionResult redirect)
        {
            return;
        }

        if (context.Filters.OfType<PreserveNavigationTargetAttribute>().Any())
        {
            return;
        }

        if (context.Filters.OfType<ContinueNavigationAttribute>().Any())
        {
            var routeValues = new RouteValueDictionary(redirect.RouteValues)
            {
                ["returnUrl"] = returnUrl
            };
            executedContext.Result = new RedirectToActionResult(
                redirect.ActionName,
                redirect.ControllerName,
                routeValues,
                redirect.Permanent,
                redirect.PreserveMethod,
                redirect.Fragment);
            return;
        }

        executedContext.Result = new LocalRedirectResult(returnUrl);
    }

    private string? ValidarReturnUrl(ActionExecutingContext context, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl) || returnUrl.Length > MaxReturnUrlLength)
        {
            return null;
        }

        var urlHelper = _urlHelperFactory.GetUrlHelper(context);
        if (!urlHelper.IsLocalUrl(returnUrl))
        {
            return null;
        }

        var request = context.HttpContext.Request;
        if (Uri.TryCreate($"{request.Scheme}://{request.Host}", UriKind.Absolute, out var origin)
            && Uri.TryCreate(origin, returnUrl, out var destino)
            && string.Equals(
                destino.AbsolutePath,
                request.PathBase.Add(request.Path).Value,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return returnUrl;
    }
}
