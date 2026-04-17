namespace Rezervacie.Api.Models.Tables;

public class Amenities
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; }
    public string IconSlug { get; set; }
    public string IconPack { get; set; }
}

public class AvailabilityOverrides
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Reason { get; set; }
}

public class Properties
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public decimal PricePerNight { get; set; }
    public int MaxGuests { get; set; }
    public int MinGuests { get; set; }
    public string City { get; set; }
    public string Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Slug { get; set; }
}

public class PropertyImages
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string ImageUrl { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
}

public class Reservations
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string GuestName { get; set; }
    public string GuestEmail { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public int SpacesUsed { get; set; } // Nové pole pro počet využitých míst/izieb
}

public class Reviews
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid? ReservationId { get; set; }
    public string UserId { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; }
    public string? OwnerReply { get; set; }
    public DateTime? RepliedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AnalyticsEvents
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string EventName { get; set; } = string.Empty;
    public string? Route { get; set; }
    public DateTime OccurredAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string? MetadataJson { get; set; }
}