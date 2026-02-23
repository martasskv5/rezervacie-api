using System.ComponentModel.DataAnnotations;

namespace Rezervacie.Api.Models.Tables;

public class Amenities
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string IconSlug { get; set; }
    public string IconPack { get; set; }
}