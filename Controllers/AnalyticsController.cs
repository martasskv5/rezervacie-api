using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

    /// <summary>
    /// Get dashboard summary statistics for admin dashboard (Admin only)
    /// </summary>
    [HttpGet("dashboard-summary")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DashboardSummaryDto>> GetDashboardSummary()
    {
        try
        {
            var totalUsers = await _context.Users.CountAsync();
            
            var activeProperties = await _context.Properties
                .CountAsync(p => p.IsActive);
            
            var currentMonth = DateTime.UtcNow;
            var bookingsThisMonth = await _context.Reservations
                .CountAsync(r => r.CreatedAt.Year == currentMonth.Year && 
                                  r.CreatedAt.Month == currentMonth.Month &&
                                  r.Status == "Confirmed");

            // TODO: Calculate revenue from confirmed reservations if applicable
            var revenue = 0m;

            var summary = new DashboardSummaryDto
            {
                TotalUsers = totalUsers,
                ActiveProperties = activeProperties,
                BookingsThisMonth = bookingsThisMonth,
                Revenue = revenue
            };

            return Ok(new { data = summary });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving dashboard summary");
            return StatusCode(500, "An error occurred while retrieving dashboard summary");
        }
    }

    /// <summary>
    /// Get recent users registered in the last N days (Admin only)
    /// </summary>
    /// <param name="days">Number of days to look back (default: 7)</param>
    /// <param name="limit">Maximum number of users to return (default: 10, max: 100)</param>
    [HttpGet("users/recent")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<RecentUserDto>>> GetRecentUsers(
        [FromQuery] int days = 7,
        [FromQuery] int limit = 10)
    {
        try
        {
            limit = Math.Min(Math.Max(limit, 1), 100); // Clamp between 1 and 100
            var cutoffDate = DateTime.UtcNow.AddDays(-days);

            // Cast to ApplicationUser to access custom properties
            var recentUsers = await _context.Users
                .OfType<Models.ApplicationUser>()
                .Where(u => u.UserName != null && 
                           (u.CreatedAt ?? DateTime.UtcNow) >= cutoffDate)
                .OrderByDescending(u => u.CreatedAt ?? DateTime.UtcNow)
                .Take(limit)
                .Select(u => new RecentUserDto
                {
                    Id = u.Id,
                    Name = u.Name ?? u.UserName ?? "Unknown",
                    Email = u.Email ?? string.Empty,
                    SignupDate = u.CreatedAt ?? DateTime.UtcNow
                })
                .ToListAsync();

            return Ok(new { data = recentUsers });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving recent users");
            return StatusCode(500, "An error occurred while retrieving recent users");
        }
    }

    /// <summary>
    /// Get user registration trend for the last N days (Admin only)
    /// </summary>
    /// <param name="days">Number of days to include (default: 30)</param>
    [HttpGet("users/registration-trend")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<TrendDataDto>>> GetRegistrationTrend(
        [FromQuery] int days = 30)
    {
        try
        {
            days = Math.Max(days, 1);
            var startDate = DateTime.UtcNow.AddDays(-days).Date;

            var trendData = await _context.Users
                .OfType<Models.ApplicationUser>()
                .Where(u => u.CreatedAt != null && u.CreatedAt >= startDate)
                .GroupBy(u => u.CreatedAt!.Value.Date)
                .OrderBy(g => g.Key)
                .Select(g => new TrendDataDto
                {
                    Date = g.Key.ToString("yyyy-MM-dd"),
                    Count = g.Count()
                })
                .ToListAsync();

            // Fill in missing dates with 0 count
            var allDates = Enumerable.Range(0, days)
                .Select(i => startDate.AddDays(i))
                .ToList();

            var trendDict = trendData.ToDictionary(t => DateTime.Parse(t.Date).Date);
            var filledTrend = allDates
                .Select(date => new TrendDataDto
                {
                    Date = date.ToString("yyyy-MM-dd"),
                    Count = trendDict.ContainsKey(date) ? trendDict[date].Count : 0
                })
                .ToList();

            return Ok(new { data = filledTrend });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving registration trend");
            return StatusCode(500, "An error occurred while retrieving registration trend");
        }
    }

    /// <summary>
    /// Get property distribution by owner (Admin only)
    /// </summary>
    [HttpGet("properties/distribution")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<PropertyDistributionDto>>> GetPropertyDistribution()
    {
        try
        {
            var distribution = await _context.Properties
                .GroupBy(p => p.OwnerId ?? "Unknown")
                .OrderByDescending(g => g.Count())
                .Select(g => new PropertyDistributionDto
                {
                    OwnerName = g.Key,
                    PropertyCount = g.Count()
                })
                .ToListAsync();

            return Ok(new { data = distribution });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving property distribution");
            return StatusCode(500, "An error occurred while retrieving property distribution");
        }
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
