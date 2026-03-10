using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class AvailabilityOverrides
{
    public string Id { get; set; }
    public string PropertyId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Reason { get; set; }
}