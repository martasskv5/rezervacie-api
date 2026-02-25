namespace Rezervacie.Api.Models.DTOs;

public record GetProperties(
    Guid Id,
    Guid OwnerId,
    string Title,
    string Description,
    string PricePerNight,
    string MaxGuests,
    string City,
    string Address,
    string Latitude,
    string Longitude,
    string IsActive,
    string Slug
);