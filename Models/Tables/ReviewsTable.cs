using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class Reviews
{
    public string Id { get; set; }
    public string PropertyId { get; set; }
    public string ReservationId { get; set; }
    public string UserId { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; }
    public string? OwnerReply { get; set; }
    public DateTime? RepliedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}