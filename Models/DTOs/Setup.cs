namespace Rezervacie.Api.Models.DTOs;

public record Setup(
    string Title,
    string Description,
    string PricePerNight,
    string MaxGuests,
    string City,
    string Address,
    string Latitude,
    string Longitude,
    string Slug
);