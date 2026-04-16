using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.DTOs;

public record AnalyticsBatchRequest
{
    [Required]
    [MinLength(1)]
    [MaxLength(100)]
    public AnalyticsEventRequest[] Events { get; init; } = [];
}

public record AnalyticsEventRequest
{
    [Required]
    [MaxLength(100)]
    public string EventName { get; init; } = string.Empty;

    [MaxLength(300)]
    public string? Route { get; init; }

    [Required]
    public string OccurredAt { get; init; } = string.Empty;

    public Dictionary<string, string>? Metadata { get; init; }
}
