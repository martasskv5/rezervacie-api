using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Constants;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models.Tables;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class DataController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DataController> _logger;

    public DataController(ApplicationDbContext context, ILogger<DataController> logger)
    {
        _context = context;
        _logger = logger;
    }

    Guid? Slug2Id(string slug)
    {
        var property = _context.Properties.FirstOrDefault(p => p.Slug == slug);
        return property?.Id;
    }

    [HttpGet("{slug}/properties")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(GetProperties))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<GetProperties> GetProperties(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return BadRequest("Slug parameter is required.");
        }

        var properties = _context.Properties.ToList();

        properties = [.. properties.Where(p => p.Slug == slug)];
        return Ok(properties[0]);
    }

    [HttpGet("{slug}/amenities")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<GetAmenities>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<GetAmenities>> GetAmenities(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return BadRequest("Slug parameter is required.");
        }

        Guid? propertyId = Slug2Id(slug);
        if (propertyId == null)
        {
            return NotFound("Property with the given slug not found.");
        }

        var amenities = _context.Amenities.Where(a => a.PropertyId == propertyId).ToList();
        return Ok(amenities);
    }

    // Client Setup
    [Authorize(Roles = Roles.User)]
    [HttpPost("setup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<Setup> PostSetup(Setup data)
    {
        // Validate the incoming data
        if (string.IsNullOrEmpty(data.Title) || string.IsNullOrEmpty(data.Description) || string.IsNullOrEmpty(data.PricePerNight) ||
            string.IsNullOrEmpty(data.MaxGuests) || string.IsNullOrEmpty(data.City) ||
            string.IsNullOrEmpty(data.Address) || string.IsNullOrEmpty(data.Latitude) ||
            string.IsNullOrEmpty(data.Longitude) || string.IsNullOrEmpty(data.Slug))
        {
            return BadRequest("All fields are required.");
        }

        // Get the owner id from the authenticated user
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(ownerId, out var ownerGuid)) {
            // Create a new property based on the incoming data
            var property = new Properties
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerGuid,
                Title = data.Title,
                Description = data.Description,
                PricePerNight = decimal.TryParse(data.PricePerNight, out var price) ? price : 0,
                MaxGuests = int.TryParse(data.MaxGuests, out var maxGuests) ? maxGuests : 0,
                City = data.City,
                Address = data.Address,
                Latitude = double.TryParse(data.Latitude, out var latitude) ? latitude : 0,
                Longitude = double.TryParse(data.Longitude, out var longitude) ? longitude : 0,
                Slug = data.Slug,
            };
            _context.Properties.Add(property);
            _context.SaveChanges();
            return Ok(property);
        }
        return BadRequest("User ID claim is missing.");

    }

}