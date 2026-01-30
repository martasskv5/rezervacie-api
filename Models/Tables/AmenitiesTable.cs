using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class AmenitiesTable
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string IconSlug { get; set; }
}