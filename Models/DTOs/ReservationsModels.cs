using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.DTOs;
public class ReservationData
{
    [Key]
    public int Id { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int SpacesUsed { get; set; }
}