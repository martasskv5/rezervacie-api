using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Constants;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Models.DTOs.Setup;
using Rezervacie.Api.Data;
using PropertyTable = Rezervacie.Api.Models.Tables.Properties;
using AmenitiesTable = Rezervacie.Api.Models.Tables.Amenities;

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
    [Authorize]
    [HttpPost("setup")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PropertySetupResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<PropertySetupResponse> PostSetup(Properties data)
    {
        // Validate the incoming data
        if (string.IsNullOrEmpty(data.Title) || string.IsNullOrEmpty(data.Description) || data.PricePerNight <= 0 ||
            data.MaxGuests <= 0 || string.IsNullOrEmpty(data.City) ||
            string.IsNullOrEmpty(data.Address) || data.Latitude == 0 ||
            data.Longitude == 0 || string.IsNullOrEmpty(data.Slug))
        {
            return BadRequest("All fields are required.");
        }

        // Check if the slug is unique
        if (_context.Properties.Any(p => p.Slug == data.Slug))
        {
            return BadRequest("Slug must be unique. A property with this slug already exists.");
        }

        // Get the owner id from the authenticated user
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(ownerId, out var ownerGuid)) {

            // Check if the user already has a property
            if (_context.Properties.Any(p => p.OwnerId == ownerGuid))
            {
                return BadRequest("User already has a property. Only one property per user is allowed.");
            }

            // Create a new property based on the incoming data
            var property = new PropertyTable
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerGuid,
                Title = data.Title,
                Description = data.Description,
                PricePerNight = data.PricePerNight,
                MaxGuests = data.MaxGuests,
                City = data.City,
                Address = data.Address,
                Latitude = data.Latitude,
                Longitude = data.Longitude,
                Slug = data.Slug,
            };
            _context.Properties.Add(property);
            _context.SaveChanges();
            return Ok(new PropertySetupResponse(property.Id));
        }
        return Unauthorized("User ID claim is missing.");
    }


    [Authorize]
    [HttpPost("setup/amenities")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult PostAmenities(Amenities data)
    {
        // Validate the incoming data
        if (string.IsNullOrEmpty(data.Name) || string.IsNullOrEmpty(data.IconSlug) || string.IsNullOrEmpty(data.IconPack))
        {
            return BadRequest("All fields are required.");
        }

        // Check if the property exists
        var property = _context.Properties.FirstOrDefault(p => p.Id == Guid.Parse(data.PropertyId));
        if (property == null)
        {
            return BadRequest("Property with the given ID does not exist.");
        }

        // Get the owner id from the authenticated user
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(ownerId, out var ownerGuid)) {

            // Check if the authenticated user is the owner of the property
            if (property.OwnerId != ownerGuid)
            {
                return Unauthorized("You are not authorized to add amenities to this property.");
            }

            // Get the property ID from user id
            var propertyId = property.Id;

            // Create a new amenity based on the incoming data
            var amenity = new AmenitiesTable
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                Name = data.Name,
                IconSlug = data.IconSlug,
                IconPack = data.IconPack
            };
            _context.Amenities.Add(amenity);
            _context.SaveChanges();
            return Ok();
        }
        return Unauthorized("User ID claim is missing.");
    }
}