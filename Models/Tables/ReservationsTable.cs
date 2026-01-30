using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class Reservations
{
    public string Id { get; set; }
    public string PropertyId { get; set; }
    public string GuestName { get; set; }
    public string GuestEmail { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; }
    public DateTime CreatedAt { get; set; }
}