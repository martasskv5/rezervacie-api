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

    static bool ValidatePropertySetup(Setup.PropertySetupRequest property)
    {
        if (
            string.IsNullOrEmpty(property.Title) 
            || string.IsNullOrEmpty(property.Description) 
            || property.PricePerNight <= 0 
            || property.MaxGuests <= 0 
            || string.IsNullOrEmpty(property.City) 
            || string.IsNullOrEmpty(property.Address)
            || string.IsNullOrEmpty(property.Slug))
        {
            return false;
        }
        return true;
    }

    static bool ValidateAmenitySetup(Setup.Amenity[] amenities)
    {
        if (amenities == null || amenities.Length == 0)
        {
            return false;
        }
        foreach (var amenity in amenities)
        {
            if (string.IsNullOrEmpty(amenity.Name) || string.IsNullOrEmpty(amenity.IconSlug) || string.IsNullOrEmpty(amenity.IconPack))
            {
                return false;
            }
        }
        return true;
    }

    static bool ValidateImageSetup(Setup.ImageFile[] images)
    {
        if (images == null || images.Length == 0)
        {
            return false;
        }
        foreach (var image in images)
        {
            if (string.IsNullOrEmpty(image.Name) || image.Size <= 0 || image.File == null)
            {
                return false;
            }
        }
        return true;
    }

    static bool ValidateSetup(Setup.SetupRequest setup)
    {
        if (setup == null)
        {
            return false;
        }
        if (!ValidatePropertySetup(setup.Property))
        {
            return false;
        }
        if (!ValidateAmenitySetup(setup.Amenities))
        {
            return false;
        }
        if (!ValidateImageSetup(setup.Images))
        {
            return false;
        }
        return true;
    }

    // Client Setup
    [Authorize]
    [HttpPost("setup")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Setup.SetupRequest))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Setup.SetupRequest>> PostSetup(Setup.SetupRequest data)
    {
        // Validate the incoming data
        if (!ValidateSetup(data))
        {
            return BadRequest("All fields are required.");
        }

        // Check if the slug is unique
        if (_context.Properties.Any(p => p.Slug == data.Property.Slug))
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
            return BadRequest("You already have a property. Only one property per user is allowed.");
        }

        if (Guid.TryParse(ownerId, out var ownerGuid))
        {

            // Create a new property based on the incoming data
            var propertyData = data.Property;
            var latitude = propertyData.Latitude;
            var longitude = propertyData.Longitude;

            if (latitude == 0 || longitude == 0)
            {
                // Call Nominatim API to get latitude and longitude from address
                var nominatimUrl = $"https://nominatim.openstreetmap.org/search?format=json&q={Uri.EscapeDataString(propertyData.Address)}";
                using var httpClient = new HttpClient();
                var response = httpClient.GetAsync(nominatimUrl).Result;
                if (response.IsSuccessStatusCode)
                {
                    var content = response.Content.ReadAsStringAsync().Result;
                    var nominatimResults = System.Text.Json.JsonSerializer.Deserialize<List<Get.NominatimResponse>>(content);
                    if (nominatimResults != null && nominatimResults.Count > 0)
                    {
                        latitude = double.Parse(nominatimResults[0].Lat);
                        longitude = double.Parse(nominatimResults[0].Lon);
                    }
                }
            }

            var property = new Tables.Properties
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerId,
                Title = propertyData.Title,
                Description = propertyData.Description,
                PricePerNight = propertyData.PricePerNight,
                MaxGuests = propertyData.MaxGuests,
                City = propertyData.City,
                Address = propertyData.Address,
                Latitude = latitude,
                Longitude = longitude,
                Slug = propertyData.Slug,
                IsActive = propertyData.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _context.Properties.Add(property);

            Tables.Amenities[] amenities = new Tables.Amenities[data.Amenities.Length];

            for (int i = 0; i < data.Amenities.Length; i++)
            {
                var amenityData = data.Amenities[i];
                amenities[i] = new Tables.Amenities
                {
                    Id = Guid.NewGuid(),
                    PropertyId = property.Id,
                    Name = amenityData.Name,
                    IconSlug = amenityData.IconSlug,
                    IconPack = amenityData.IconPack
                };
            }

            _context.Amenities.AddRange(amenities);

            Tables.PropertyImages[] images = new Tables.PropertyImages[data.Images.Length];

            for (int i = 0; i < data.Images.Length; i++)
            {
                var imageData = data.Images[i];

                // Upload the image file to /www/rezervacie-images/{onwerId}/{propertyId}/{imageName}
                var uploadPath = Path.Combine("www", "rezervacie-images", ownerId, property.Id.ToString(), imageData.Name);
                if (!Directory.Exists(Path.GetDirectoryName(uploadPath)))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(uploadPath));
                }

                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(imageData.Name);
                var filePath = Path.Combine(uploadPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await imageData.File.CopyToAsync(stream);
                }

                // Here you would typically upload the image to a storage service and get the URL
                // For demonstration purposes, we will just use a placeholder URL
                var imageUrl = $"/images/{ownerId}/{property.Id}/{fileName}";

                images[i] = new Tables.PropertyImages
                {
                    Id = Guid.NewGuid(),
                    PropertyId = property.Id,
                    ImageUrl = imageUrl,
                    IsPrimary = i == 0, // Set the first image as primary
                    SortOrder = i
                };
            }

            _context.PropertyImages.AddRange(images);
            _context.SaveChanges();
            return Ok(new Setup.PropertySetupResponse(property.Id));
        }
        return Unauthorized("User ID claim is missing.");
    }


    // [Authorize]
    // [HttpPost("setup/amenities")]
    // [ProducesResponseType(StatusCodes.Status200OK)]
    // [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // public ActionResult PostAmenities(Setup.AmenitySetupRequest data)
    // {
    //     // Validate the incoming data
    //     if (!ValidateAmenitySetup(data.Amenities))
    //     {
    //         return BadRequest("All fields are required.");
    //     }

    //     // Check if the property exists
    //     var property = _context.Properties.FirstOrDefault(p => p.Id == Guid.Parse(data.PropertyId));
    //     if (property == null)
    //     {
    //         return BadRequest("Property with the given ID does not exist.");
    //     }

    //     // Get the owner id from the authenticated user
    //     var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
    //     if (string.IsNullOrEmpty(ownerId))
    //     {
    //         return Unauthorized("User ID claim is missing.");
    //     }

    //     // Check if the authenticated user is the owner of the property
    //     if (property.OwnerId != ownerId)
    //     {
    //         return Unauthorized("You are not authorized to add amenities to this property.");
    //     }

    //     // Get the property ID from user id
    //     var propertyId = property.Id;

    //     // Create a new amenity based on the incoming data
    //     Tables.Amenities[] amenities = new Tables.Amenities[data.Amenities.Length];
    //     for (int i = 0; i < data.Amenities.Length; i++)
    //     {
    //         var amenityData = data.Amenities[i];
    //         if (string.IsNullOrEmpty(amenityData.Name) || string.IsNullOrEmpty(amenityData.IconSlug) || string.IsNullOrEmpty(amenityData.IconPack))
    //         {
    //             return BadRequest($"All fields are required for amenity at index {i}.");
    //         }

    //         var amenity = new Tables.Amenities
    //         {
    //             Id = Guid.NewGuid(),
    //             PropertyId = propertyId,
    //             Name = amenityData.Name,
    //             IconSlug = amenityData.IconSlug,
    //             IconPack = amenityData.IconPack
    //         };
    //         _context.Amenities.Add(amenity);
    //     }
    //     _context.SaveChanges();
    //     return Ok();
    // }
}