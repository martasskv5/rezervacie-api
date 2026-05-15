using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models.DTOs;
using Tables = Rezervacie.Api.Models.Tables;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize(Policy = "AuthenticatedOnly")]
public class AnalyticsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(ApplicationDbContext context, ILogger<AnalyticsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpPost("events")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> TrackEvents([FromBody] AnalyticsBatchRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (request.Events.Length > 100)
        {
            return BadRequest("Maximum 100 events per batch is allowed.");
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var nowUtc = DateTime.UtcNow;

        var entities = request.Events
            .Select(evt => new Tables.AnalyticsEvents
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EventName = evt.EventName.Trim(),
                Route = string.IsNullOrWhiteSpace(evt.Route) ? null : evt.Route.Trim(),
                OccurredAt = ParseUtcOrFallback(evt.OccurredAt, nowUtc),
                ReceivedAt = nowUtc,
                MetadataJson = evt.Metadata is null ? null : JsonSerializer.Serialize(evt.Metadata),
            })
            .ToList();

        await _context.AnalyticsEvents.AddRangeAsync(entities);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Stored {Count} analytics event(s) for user {UserId}", entities.Count, userId ?? "anonymous");

        return Accepted(new { stored = entities.Count });
    }

    private static DateTime ParseUtcOrFallback(string occurredAt, DateTime fallbackUtc)
    {
        if (DateTimeOffset.TryParse(
                occurredAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal,
                out var parsed))
        {
            return parsed.UtcDateTime;
        }

        return fallbackUtc;
    }
}
