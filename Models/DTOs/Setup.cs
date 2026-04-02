namespace Rezervacie.Api.Models.DTOs.Setup
{
    public record PropertySetupRequest(
        string Title,
        string Description,
        decimal PricePerNight,
        int MaxGuests,
        int MinGuests,
        string City,
        string Address,
        double Latitude,
        double Longitude,
        string Slug,
        bool IsActive
    );

    public record PropertySetupResponse(
        Guid Id
    );

    public record AmenitySetupRequest(
        string PropertyId,
        Amenity[] Amenities
    );

    public record Amenity(
        string Name,
        string IconSlug,
        string IconPack
    );

    public record SetupRequest(
        PropertySetupRequest Property,
        Amenity[] Amenities
    );

    public record SetupFormRequest(
        string Property,
        string Amenities,
        IFormFile[] Images
    );
}