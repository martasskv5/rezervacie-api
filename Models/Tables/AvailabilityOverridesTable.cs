using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class AvailabilityOverrides
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Reason { get; set; }
}