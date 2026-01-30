using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class PropertyAmenitiesTable
{
    public string Id { get; set; }
    public string PropertyId { get; set; }
    public string AmenityId { get; set; }
}