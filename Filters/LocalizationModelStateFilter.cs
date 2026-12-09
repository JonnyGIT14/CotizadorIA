using CotizadorIA;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;

namespace CotizadorIA.Filters;

public sealed class LocalizationModelStateFilter : IAsyncActionFilter
{
    private readonly IStringLocalizer<SharedResource> _localizer;

    public LocalizationModelStateFilter(IStringLocalizer<SharedResource> localizer)
    {
        _localizer = localizer;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        await next();

        foreach (var entry in context.ModelState.Values)
        {
            var errors = entry.Errors.ToArray();
            if (errors.Length == 0)
            {
                continue;
            }

            entry.Errors.Clear();
            foreach (var error in errors)
            {
                if (error.Exception is not null || string.IsNullOrWhiteSpace(error.ErrorMessage))
                {
                    entry.Errors.Add(error);
                    continue;
                }

                var translated = _localizer[error.ErrorMessage];
                entry.Errors.Add(translated.ResourceNotFound
                    ? error
                    : new Microsoft.AspNetCore.Mvc.ModelBinding.ModelError(translated.Value));
            }
        }
    }
}
