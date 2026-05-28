namespace Rezervacie.Api.Models.DTOs.Get;

public record Properties(
    Guid Id,
    string OwnerId,
    string Title,
    string Description,
    decimal PricePerNight,
    int MaxGuests,
    int MinGuests,
    string City,
    string Address,
    double Latitude,
    double Longitude,
    bool IsActive,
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

public record NominatimResponse(
    string PlaceId,
    string Licence,
    string OsmType,
    string OsmId,
    string Lat,
    string Lon,
    string Category,
    string Type,
    int Importance,
    string AddressType,
    string Name,
    string DisplayName,
    string[] BoundingBox
);

public record ReservationData(
    string Id,
    DateTime StartDate,
    DateTime EndDate,
    int SpacesUsed
);

public record AllReservations(
    string Id,
    string propertyId,
    string GuestName,
    string GuestEmail,
    DateTime CheckIn,
    DateTime CheckOut,
    decimal TotalPrice,
    string Status,
    DateTime CreatedAt,
    int SpacesUsed
);

public record BlockData(
    string Id,
    DateTime CheckIn,
    DateTime CheckOut
);

// DTO used for search requests (bound from query string)
public record SearchRequest(
    string? Destination = null,
    DateTime? CheckIn = null,
    DateTime? CheckOut = null,
    int Adults = 2,
    int Children = 0,
    int Page = 1,
    int PageSize = 10
);