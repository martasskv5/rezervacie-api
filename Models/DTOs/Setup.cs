namespace Rezervacie.Api.Models.DTOs;

public record Setup(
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