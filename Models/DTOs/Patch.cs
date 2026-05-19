using Rezervacie.Api.Models.DTOs.Get;

namespace Rezervacie.Api.Models.DTOs.Patch;

public sealed record PatchMyPropertyRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public decimal? PricePerNight { get; init; }
    public int? MaxGuests { get; init; }
    public int? MinGuests { get; init; }
    public string? City { get; init; }
    public string? Address { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record PatchMyAmenityRequest
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? IconSlug { get; init; }
    public string? IconPack { get; init; }
}

public sealed record PatchMyImageRequest
{
    public string? Id { get; init; }
    public string? ImageUrl { get; init; }
    public bool? IsPrimary { get; init; }
    public int? SortOrder { get; init; }
}

public sealed record PatchMyImagesFormRequest
{
    public string? Patch { get; init; }
    public IFormFile[]? Images { get; init; }
}

public sealed record UpdateReservationStatusRequest
{
    public string? Status { get; init; }
}

public record UpdateBlockedDatesRequest(
    string CheckIn,
    string CheckOut
);

public sealed record EditUserRequest(
    string Id,
    string? UserName,
    string? Email,
    string? Role
);

// ==================== ADMIN PROPERTIES DTOs ====================

public sealed record AdminUpdatePropertyRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public decimal? PricePerNight { get; init; }
    public int? MaxGuests { get; init; }
    public int? MinGuests { get; init; }
    public string? City { get; init; }
    public string? Address { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public PropertyStatus? Status { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record AdminReorderImagesRequest
{
    public Guid[] ImageIds { get; init; } = Array.Empty<Guid>();
}