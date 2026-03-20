namespace Rezervacie.Api.Models.DTOs.Patch;

public sealed record PatchMyPropertyRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public decimal? PricePerNight { get; init; }
    public int? MaxGuests { get; init; }
    public string? City { get; init; }
    public string? Address { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public bool? IsActive { get; init; }
}
