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

public record Users(
    string Id,
    string UserName,
    string Email,
    string Role,
    string PropertySlug
);

// ==================== ADMIN PROPERTIES DTOs ====================

public record AdminUserSummary(
    string Id,
    string Name,
    string Email
);

public record AdminPropertyListItem(
    Guid Id,
    string Title,
    string City,
    string Address,
    decimal PricePerNight,
    PropertyStatus Status,
    bool IsActive,
    DateTime CreatedAt,
    AdminUserSummary Owner,
    int ImageCount
);

public record AdminPropertyImageDto(
    Guid Id,
    string ImageUrl,
    bool IsPrimary,
    int SortOrder,
    DateTime CreatedAt
);

public record AdminAmenityDto(
    Guid Id,
    string Name,
    string IconSlug,
    string IconPack
);

public record AdminPropertyDetail(
    Guid Id,
    string Title,
    string Description,
    decimal PricePerNight,
    int MaxGuests,
    int MinGuests,
    string City,
    string Address,
    double Latitude,
    double Longitude,
    PropertyStatus Status,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string Slug,
    AdminUserSummary Owner,
    AdminPropertyImageDto[] Images,
    AdminAmenityDto[] Amenities
);

public record AdminPaginatedProperties(
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    bool HasNextPage,
    bool HasPreviousPage,
    AdminPropertyListItem[] Items
);

// ==================== ENUMS ====================

public enum PropertyStatus
{
    Active = 0,
    Inactive = 1,
    Archived = 2
}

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