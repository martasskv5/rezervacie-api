using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Rezervacie.Api.Models.DTOs;

public class TurnstileFilter : IAsyncActionFilter
{
    private readonly TurnstileService _turnstile;

    public TurnstileFilter(TurnstileService turnstile)
    {
        _turnstile = turnstile;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var token = ExtractToken(context);
        if (string.IsNullOrWhiteSpace(token))
        {
            context.Result = new BadRequestObjectResult(new { error = "Turnstile token required" });
            return;
        }

        var remoteIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();
        var isValid = await _turnstile.VerifyAsync(token, remoteIp);

        if (!isValid)
        {
            context.Result = new BadRequestObjectResult(new { error = "Turnstile verification failed" });
            return;
        }

        await next();
    }

    private static string? ExtractToken(ActionExecutingContext context)
    {
        if (context.HttpContext.Request.Headers.TryGetValue("X-Turnstile-Token", out var headerToken) &&
            !string.IsNullOrWhiteSpace(headerToken))
        {
            return headerToken.ToString();
        }

        if (context.ActionArguments.TryGetValue("request", out var request) &&
            request is LoginRequest loginRequest &&
            !string.IsNullOrWhiteSpace(loginRequest.TurnstileToken))
        {
            return loginRequest.TurnstileToken;
        }

        return null;
    }
}