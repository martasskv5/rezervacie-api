namespace Rezervacie.Api.Models.DTOs.Setup
{

    public record Properties(
        string Title,
        string Description,
        decimal PricePerNight,
        int MaxGuests,
        string City,
        string Address,
        double Latitude,
        double Longitude,
        string Slug
    );

    public record PropertySetupResponse(
        Guid Id
    );

    public record Amenities(
        string PropertyId,
        string Name,
        string IconSlug,
        string IconPack
    );
}