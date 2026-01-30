using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class Properties
{
    public string Id { get; set; }
    public string OwnerId { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public decimal PricePerNight { get; set; }
    public int MaxGuests { get; set; }
    public string City { get; set; }
    public string Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Slug { get; set; }
}