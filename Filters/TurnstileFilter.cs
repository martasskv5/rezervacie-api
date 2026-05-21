using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

public class TurnstileFilter : IAsyncActionFilter
{
    private readonly TurnstileService _turnstile;

    public TurnstileFilter(TurnstileService turnstile)
    {
        _turnstile = turnstile;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Expect token in header or body
        if (!context.HttpContext.Request.Headers.TryGetValue("X-Turnstile-Token", out var token))
        {
            context.Result = new BadRequestObjectResult(new { error = "Turnstile token required" });
            return;
        }

        var remoteIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();
        var isValid = await _turnstile.VerifyAsync(token!, remoteIp);

        if (!isValid)
        {
            context.Result = new BadRequestObjectResult(new { error = "Turnstile verification failed" });
            return;
        }

        await next();
    }
}