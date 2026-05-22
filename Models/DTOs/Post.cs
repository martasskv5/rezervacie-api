namespace Rezervacie.Api.Models.DTOs.Post;

public record CreateReservationRequest(
    string GuestName,
    string GuestEmail,
    string CheckIn,
    string CheckOut,
    int SpacesUsed
);

public record BlockDatesRequest(
    string CheckIn,
    string CheckOut
);

// ==================== ADMIN PROPERTIES DTOs ====================

public record AdminUploadImagesResponse(
    Guid[] ImageIds
);