using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Constants;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Tables = Rezervacie.Api.Models.Tables;
using Setup = Rezervacie.Api.Models.DTOs.Setup;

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
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Get.Properties))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<Get.Properties> GetProperties(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return BadRequest("Slug parameter is required.");
        }

        var properties = _context.Properties.ToList();

        properties = [.. properties.Where(p => p.Slug == slug)];

        if (properties.Count == 0)
        {
            return NotFound("Property with the given slug not found.");
        }
        return Ok(properties[0]);
    }

    [HttpGet("{slug}/amenities")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.Amenities>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<Get.Amenities>> GetAmenities(string slug)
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

    [HttpGet("{slug}/images")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.PropertyImages>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<Get.PropertyImages>> GetImages(string slug)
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
        Console.WriteLine($"Fetching images for property ID: {propertyId}");

        // For demonstration purposes, we return a static list of image URLs.
        // In a real application, you would retrieve these from your database or storage service.
        var images = _context.PropertyImages; //.Where(i => i.PropertyId == propertyId).ToList();

        return Ok(images);
    }

    // Client Setup
    [Authorize]
    [HttpPost("setup")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Setup.PropertySetupResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<Setup.PropertySetupResponse> PostSetup(Setup.PropertySetupRequest data)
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
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        // Check if the user already has a property
        if (_context.Properties.Any(p => p.OwnerId == ownerId))
        {
            return BadRequest("User already has a property. Only one property per user is allowed.");
        }

        if (Guid.TryParse(ownerId, out var ownerGuid))
        {

            // Create a new property based on the incoming data
            var property = new Tables.Properties
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerId,
                Title = data.Title,
                Description = data.Description,
                PricePerNight = data.PricePerNight,
                MaxGuests = data.MaxGuests,
                City = data.City,
                Address = data.Address,
                Latitude = data.Latitude,
                Longitude = data.Longitude,
                Slug = data.Slug,
                IsActive = data.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _context.Properties.Add(property);
            _context.SaveChanges();
            return Ok(new Setup.PropertySetupResponse(property.Id));
        }
        return Unauthorized("User ID claim is missing.");
    }


    [Authorize]
    [HttpPost("setup/amenities")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult PostAmenities(Setup.AmenitySetupRequest data)
    {
        // Validate the incoming data
        if (data.Amenities == null || !data.Amenities.Any())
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
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        // Check if the authenticated user is the owner of the property
        if (property.OwnerId != ownerId)
        {
            return Unauthorized("You are not authorized to add amenities to this property.");
        }

        // Get the property ID from user id
        var propertyId = property.Id;

        // Create a new amenity based on the incoming data
        
        for (int i = 0; i < data.Amenities.Length; i++)
        {
            var amenityData = data.Amenities[i];
            if (string.IsNullOrEmpty(amenityData.Name) || string.IsNullOrEmpty(amenityData.IconSlug) || string.IsNullOrEmpty(amenityData.IconPack))
            {
                return BadRequest($"All fields are required for amenity at index {i}.");
            }

            var amenity = new Tables.Amenities
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                Name = amenityData.Name,
                IconSlug = amenityData.IconSlug,
                IconPack = amenityData.IconPack
            };
            _context.Amenities.Add(amenity);
        }
        _context.SaveChanges();
        return Ok();
    }
}