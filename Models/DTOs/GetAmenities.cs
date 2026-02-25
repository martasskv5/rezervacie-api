namespace Rezervacie.Api.Models.DTOs;

public record GetAmenities(
    Guid Id,
    Guid PropertyId,
    string Name,
    string IconSlug,
    string IconPack
);