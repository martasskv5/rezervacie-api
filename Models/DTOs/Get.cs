namespace Rezervacie.Api.Models.DTOs.Get;

public record Properties(
    Guid Id,
    Guid OwnerId,
    string Title,
    string Description,
    decimal PricePerNight,
    int MaxGuests,
    string City,
    string Address,
    double Latitude,
    double Longitude,
    string IsActive,
    string Slug
);

public record Amenities(
    Guid Id,
    string PropertyId,
    string Name,
    string IconSlug,
    string IconPack
);

public record PropertyImages(
    Guid Id,
    Guid PropertyId,
    string ImageUrl,
    bool IsPrimary,
    int SortOrder
);