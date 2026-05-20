namespace Rezervacie.Api.Models.DTOs;

/// <summary>
/// Dashboard summary statistics for admin dashboard
/// </summary>
public record DashboardSummaryDto
{
    /// <summary>
    /// Total number of users in the system
    /// </summary>
    public int TotalUsers { get; init; }

    /// <summary>
    /// Number of active properties
    /// </summary>
    public int ActiveProperties { get; init; }

    /// <summary>
    /// Number of confirmed bookings this month
    /// </summary>
    public int BookingsThisMonth { get; init; }

    /// <summary>
    /// Total revenue (if applicable)
    /// </summary>
    public decimal Revenue { get; init; }
}

/// <summary>
/// Information about a recently registered user
/// </summary>
public record RecentUserDto
{
    /// <summary>
    /// User ID
    /// </summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>
    /// User's display name
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// User's email address
    /// </summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>
    /// User registration date in UTC
    /// </summary>
    public DateTime SignupDate { get; init; }
}

/// <summary>
/// Trend data point with date and count
/// </summary>
public record TrendDataDto
{
    /// <summary>
    /// Date in ISO format (yyyy-MM-dd)
    /// </summary>
    public string Date { get; init; } = string.Empty;

    /// <summary>
    /// Count of items for that date
    /// </summary>
    public int Count { get; init; }
}

/// <summary>
/// Property distribution by owner
/// </summary>
public record PropertyDistributionDto
{
    /// <summary>
    /// Owner name or ID
    /// </summary>
    public string OwnerName { get; init; } = string.Empty;

    /// <summary>
    /// Number of properties owned by this owner
    /// </summary>
    public int PropertyCount { get; init; }
}
