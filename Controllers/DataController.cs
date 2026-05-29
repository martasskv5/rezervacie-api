using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rezervacie.Api.Models;
using Rezervacie.Api.Constants;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;
using System.Text.Json;
using System.Globalization;
using System.Security.Cryptography;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Tables = Rezervacie.Api.Models.Tables;
using Setup = Rezervacie.Api.Models.DTOs.Setup;
using Patch = Rezervacie.Api.Models.DTOs.Patch;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class DataController : ControllerBase
{

    private readonly ApplicationDbContext _context;
    private readonly ILogger<DataController> _logger;
    private readonly IConfiguration _configuration;

    public DataController(ApplicationDbContext context, ILogger<DataController> logger, IConfiguration configuration)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
    }

    private string GetUploadRootPath()
    {
        var uploadRootPath = _configuration["Uploads:RootPath"];
        if (string.IsNullOrWhiteSpace(uploadRootPath))
        {
            uploadRootPath = Path.Combine("www", "rezervacie-images");
        }

        return uploadRootPath;
    }

    private string EnsureUploadPath(string ownerId, Guid propertyId)
    {
        var uploadRootPath = GetUploadRootPath();
        var uploadPath = Path.Combine(uploadRootPath, ownerId, propertyId.ToString());
        if (!Directory.Exists(uploadPath))
        {
            Directory.CreateDirectory(uploadPath);
        }

        return uploadPath;
    }

    private static string CreateHashedFileName(string originalFileName)
    {
        var fileExtension = Path.GetExtension(originalFileName);
        var salt = Guid.NewGuid().ToString("N");
        var source = $"{originalFileName}|{DateTime.UtcNow.Ticks}|{salt}";
        var hashBytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source));
        var hash = Convert.ToHexString(hashBytes).ToLowerInvariant();
        return $"{hash}{fileExtension}";
    }

    private async Task<List<Tables.PropertyImages>> SaveImagesAsync(string ownerId, Guid propertyId, IFormFile[] images)
    {
        var uploadPath = EnsureUploadPath(ownerId, propertyId);
        var currentImagesCount = _context.PropertyImages.Count(i => i.PropertyId == propertyId);
        var createdImages = new List<Tables.PropertyImages>();

        for (int i = 0; i < images.Length; i++)
        {
            var imageFile = images[i];
            if (imageFile.Length <= 0)
            {
                continue;
            }

            var fileName = CreateHashedFileName(imageFile.FileName);
            var filePath = Path.Combine(uploadPath, fileName);

            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            var imageUrl = $"/images/{ownerId}/{propertyId}/{fileName}";
            var imageEntity = new Tables.PropertyImages
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                ImageUrl = imageUrl,
                IsPrimary = currentImagesCount == 0 && i == 0,
                SortOrder = currentImagesCount + i,
            };

            createdImages.Add(imageEntity);
        }

        return createdImages;
    }

    private static void NormalizeImageOrdering(List<Tables.PropertyImages> images)
    {
        if (images.Count == 0)
        {
            return;
        }

        var ordered = images
            .OrderBy(i => i.SortOrder)
            .ThenByDescending(i => i.IsPrimary)
            .ThenBy(i => i.Id)
            .ToList();

        for (int index = 0; index < ordered.Count; index++)
        {
            ordered[index].SortOrder = index;
            ordered[index].IsPrimary = index == 0;
        }
    }

    Guid? Slug2Id(string slug)
    {
        if (Guid.TryParse(slug, out var guid))
        {
            return guid;
        }

        var property = _context.Properties.FirstOrDefault(p => p.Slug == slug);
        return property?.Id;
    }

    bool ValidateProperty(Get.Properties property)
    {
        if (property == null)
        {
            return false;
        }
        if (string.IsNullOrEmpty(property.Title) || string.IsNullOrEmpty(property.Description) || property.PricePerNight <= 0 || property.MaxGuests <= 0 || string.IsNullOrEmpty(property.City) || string.IsNullOrEmpty(property.Address))
        {
            return false;
        }
        return true;
    }

    static bool ValidatePropertyPatch(Patch.PatchMyPropertyRequest patch)
    {
        var hasChanges =
            patch.Title is not null
            || patch.Description is not null
            || patch.PricePerNight.HasValue
            || patch.MaxGuests.HasValue
            || patch.City is not null
            || patch.Address is not null
            || patch.Latitude.HasValue
            || patch.Longitude.HasValue
            || patch.IsActive.HasValue;

        if (!hasChanges)
        {
            return false;
        }

        if (patch.Title is not null && string.IsNullOrWhiteSpace(patch.Title))
        {
            return false;
        }

        if (patch.Description is not null && string.IsNullOrWhiteSpace(patch.Description))
        {
            return false;
        }

        if (patch.City is not null && string.IsNullOrWhiteSpace(patch.City))
        {
            return false;
        }

        if (patch.Address is not null && string.IsNullOrWhiteSpace(patch.Address))
        {
            return false;
        }

        if (patch.PricePerNight.HasValue && patch.PricePerNight.Value <= 0)
        {
            return false;
        }

        if (patch.MaxGuests.HasValue && patch.MaxGuests.Value <= 0)
        {
            return false;
        }

        return true;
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

        var property = _context.Properties
            .AsNoTracking()
            .FirstOrDefault(p => p.Slug == slug || p.Id.ToString() == slug);

        if (property is null)
        {
            return NotFound("Property with the given slug not found.");
        }

        var dto = new Get.Properties(
            property.Id,
            property.OwnerId,
            property.Title,
            property.Description,
            property.PricePerNight,
            property.MaxGuests,
            property.MinGuests,
            property.City,
            property.Address,
            property.Latitude,
            property.Longitude,
            property.IsActive,
            property.Slug
        );

        return Ok(dto);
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
        var images = _context.PropertyImages.Where(i => i.PropertyId == propertyId).ToList();

        return Ok(images);
    }

    [HttpGet("menu/regions")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<string>))]
    public ActionResult<IEnumerable<string>> GetMenuRegions()
    {
        var regions = _context.Properties
            .AsNoTracking()
            .Where(p => p.IsActive && !string.IsNullOrEmpty(p.City))
            .Select(p => p.City.Trim())
            .Distinct()
            .OrderBy(c => c)
            .Take(50)
            .ToList();

        return Ok(regions);
    }

    static bool ValidatePropertySetup(Setup.PropertySetupRequest property)
    {
        if (
            string.IsNullOrEmpty(property.Title)
            || string.IsNullOrEmpty(property.Description)
            || property.PricePerNight <= 0
            || property.MaxGuests <= 0
            || property.MinGuests <= 0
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
        // Amenities are optional during setup.
        if (amenities == null)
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

    static bool ValidateImageSetup(IFormFile[] images)
    {
        if (images == null || images.Length == 0)
        {
            return false;
        }
        foreach (var image in images)
        {
            if (string.IsNullOrEmpty(image.FileName) || image.Length <= 0)
            {
                return false;
            }
        }
        return true;
    }

    static bool ValidateSetup(Setup.SetupRequest setup, IFormFile[] images)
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
        if (!ValidateImageSetup(images))
        {
            return false;
        }
        return true;
    }

    // Client Setup
    [Authorize]
    [HttpPost("setup")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Setup.PropertySetupResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Setup.PropertySetupResponse>> PostSetup([FromForm] Setup.SetupFormRequest formData)
    {
        Setup.PropertySetupRequest? propertyRequest;
        Setup.Amenity[]? amenitiesRequest;
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        try
        {
            propertyRequest = JsonSerializer.Deserialize<Setup.PropertySetupRequest>(formData.Property, jsonOptions);
            amenitiesRequest = JsonSerializer.Deserialize<Setup.Amenity[]>(formData.Amenities, jsonOptions);
        }
        catch (JsonException)
        {
            return BadRequest("Invalid setup payload format.");
        }

        if (propertyRequest == null || amenitiesRequest == null)
        {
            return BadRequest("Property and amenities are required.");
        }

        var data = new Setup.SetupRequest(propertyRequest, amenitiesRequest);

        // Validate the incoming data
        if (!ValidateSetup(data, formData.Images))
        {
            return BadRequest("Invalid setup payload. Ensure property fields are filled, amenities have name/icon values, and at least one image is uploaded.");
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
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Create a new property based on the incoming data
            var propertyData = data.Property;
            var latitude = propertyData.Latitude;
            var longitude = propertyData.Longitude;

            if (latitude == 0 || longitude == 0)
            {
                // Call Nominatim API to get latitude and longitude from address
                try
                {
                    var nominatimUrl = $"https://nominatim.openstreetmap.org/search?format=json&q={Uri.EscapeDataString(propertyData.Address)}";
                    using var httpClient = new HttpClient();
                    httpClient.DefaultRequestHeaders.Add("User-Agent", "Rezervacie-API/1.0");

                    var response = await httpClient.GetAsync(nominatimUrl);
                    if (response.IsSuccessStatusCode)
                    {
                        var content = await response.Content.ReadAsStringAsync();
                        using var document = JsonDocument.Parse(content);
                        var root = document.RootElement;

                        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            var firstResult = root[0];
                            var latString = firstResult.TryGetProperty("lat", out var latElement) ? latElement.GetString() : null;
                            var lonString = firstResult.TryGetProperty("lon", out var lonElement) ? lonElement.GetString() : null;

                            var parsedLat = double.TryParse(latString, NumberStyles.Float, CultureInfo.InvariantCulture, out var latValue);
                            var parsedLon = double.TryParse(lonString, NumberStyles.Float, CultureInfo.InvariantCulture, out var lonValue);

                            if (parsedLat && parsedLon)
                            {
                                latitude = latValue;
                                longitude = lonValue;
                                _logger.LogInformation("Geocoded address '{Address}' to ({Latitude}, {Longitude})", propertyData.Address, latitude, longitude);
                            }
                            else
                            {
                                _logger.LogWarning("Nominatim response for address '{Address}' did not contain parseable coordinates. lat='{Lat}', lon='{Lon}'", propertyData.Address, latString, lonString);
                            }
                        }
                        else
                        {
                            _logger.LogWarning("Nominatim returned no results for address '{Address}'", propertyData.Address);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Nominatim API returned status {StatusCode} for address '{Address}'", response.StatusCode, propertyData.Address);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to geocode address '{Address}'. Using coordinates as provided.", propertyData.Address);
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
                MinGuests = propertyData.MinGuests,
                City = propertyData.City,
                Address = propertyData.Address,
                Latitude = latitude,
                Longitude = longitude,
                Slug = propertyData.Slug,
                IsActive = propertyData.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _context.Properties.Add(property);
            await _context.SaveChangesAsync();

            Tables.Amenities[] amenitiesEntities = new Tables.Amenities[data.Amenities.Length];

            for (int i = 0; i < data.Amenities.Length; i++)
            {
                var amenityData = data.Amenities[i];
                amenitiesEntities[i] = new Tables.Amenities
                {
                    Id = Guid.NewGuid(),
                    PropertyId = property.Id,
                    Name = amenityData.Name,
                    IconSlug = amenityData.IconSlug,
                    IconPack = amenityData.IconPack
                };
            }

            _context.Amenities.AddRange(amenitiesEntities);

            Tables.PropertyImages[] images = new Tables.PropertyImages[formData.Images.Length];

            for (int i = 0; i < formData.Images.Length; i++)
            {
                var imageData = formData.Images[i];

                // Upload the image file to configured root path: {Uploads:RootPath}/{ownerId}/{propertyId}/{imageName}
                var uploadRootPath = _configuration["Uploads:RootPath"];
                if (string.IsNullOrWhiteSpace(uploadRootPath))
                {
                    uploadRootPath = Path.Combine("www", "rezervacie-images");
                }

                var uploadPath = Path.Combine(uploadRootPath, ownerId, property.Id.ToString());
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(imageData.FileName);
                var filePath = Path.Combine(uploadPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await imageData.CopyToAsync(stream);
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
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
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

    [Authorize]
    [HttpGet("my-property")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Get.Properties))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<Get.Properties> GetMyProperty()
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        return Ok(property);
    }

    [Authorize]
    [HttpPatch("my-property")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Get.Properties))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public ActionResult<Get.Properties> PatchProperties([FromBody] Patch.PatchMyPropertyRequest patch)
    {
        if (!ValidatePropertyPatch(patch))
        {
            return BadRequest("Invalid patch payload.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        try
        {
            if (patch.Title is not null)
            {
                property.Title = patch.Title;
            }

            if (patch.Description is not null)
            {
                property.Description = patch.Description;
            }

            if (patch.PricePerNight.HasValue)
            {
                property.PricePerNight = patch.PricePerNight.Value;
            }

            if (patch.MaxGuests.HasValue)
            {
                property.MaxGuests = patch.MaxGuests.Value;
            }

            if (patch.MinGuests.HasValue)
            {
                property.MinGuests = patch.MinGuests.Value;
            }

            if (patch.City is not null)
            {
                property.City = patch.City;
            }

            if (patch.Address is not null)
            {
                property.Address = patch.Address;
            }

            if (patch.Latitude.HasValue)
            {
                property.Latitude = patch.Latitude.Value;
            }

            if (patch.Longitude.HasValue)
            {
                property.Longitude = patch.Longitude.Value;
            }

            if (patch.IsActive.HasValue)
            {
                property.IsActive = patch.IsActive.Value;
            }

            _context.SaveChanges();
            return Ok(property);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update property with ID {PropertyId}", property.Id);
            return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while updating the property.");
        }
    }

    [Authorize]
    [HttpGet("my-amenities")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.Amenities>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<Get.Amenities>> GetMyAmenities()
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var amenities = _context.Amenities.Where(a => a.PropertyId == property.Id).ToList();
        return Ok(amenities);
    }

    [Authorize]
    [HttpPatch("my-amenities")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult PatchMyAmenities([FromBody] Patch.PatchMyAmenityRequest[] patch)
    {
        if (patch == null)
        {
            return BadRequest("Patch payload is required.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var amenities = _context.Amenities.Where(a => a.PropertyId == property.Id).ToList();
        var amenityMap = amenities.ToDictionary(a => a.Id);
        var submittedIds = new HashSet<Guid>();

        foreach (var patchAmenity in patch)
        {
            if (string.IsNullOrWhiteSpace(patchAmenity.Name)
                || string.IsNullOrWhiteSpace(patchAmenity.IconSlug)
                || string.IsNullOrWhiteSpace(patchAmenity.IconPack))
            {
                return BadRequest("Name, iconSlug and iconPack are required for each amenity.");
            }

            if (string.IsNullOrWhiteSpace(patchAmenity.Id))
            {
                var newAmenity = new Tables.Amenities
                {
                    Id = Guid.NewGuid(),
                    PropertyId = property.Id,
                    Name = patchAmenity.Name,
                    IconSlug = patchAmenity.IconSlug,
                    IconPack = patchAmenity.IconPack,
                };

                _context.Amenities.Add(newAmenity);
                submittedIds.Add(newAmenity.Id);
                continue;
            }

            if (!Guid.TryParse(patchAmenity.Id, out var amenityId))
            {
                return BadRequest($"Invalid amenity ID format: {patchAmenity.Id}.");
            }

            if (!amenityMap.TryGetValue(amenityId, out var amenity))
            {
                return BadRequest($"Amenity with ID {patchAmenity.Id} not found.");
            }

            amenity.Name = patchAmenity.Name;
            amenity.IconSlug = patchAmenity.IconSlug;
            amenity.IconPack = patchAmenity.IconPack;
            submittedIds.Add(amenityId);
        }

        var amenitiesToDelete = amenities.Where(a => !submittedIds.Contains(a.Id)).ToList();
        if (amenitiesToDelete.Count != 0)
        {
            _context.Amenities.RemoveRange(amenitiesToDelete);
        }

        _context.SaveChanges();
        var updatedAmenities = _context.Amenities.Where(a => a.PropertyId == property.Id).ToList();
        return Ok(updatedAmenities);
    }

    [Authorize]
    [HttpGet("my-images")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.PropertyImages>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<Get.PropertyImages>> GetMyImages()
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var images = _context.PropertyImages.Where(i => i.PropertyId == property.Id).ToList();
        return Ok(images);
    }

    [Authorize]
    [HttpPost("my-images")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.PropertyImages>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<Get.PropertyImages>>> PostMyImages([FromForm] IFormFile[] images)
    {
        if (images == null || images.Length == 0)
        {
            return BadRequest("At least one image file is required.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var createdImages = await SaveImagesAsync(ownerId, property.Id, images);

        if (createdImages.Count == 0)
        {
            return BadRequest("No valid image files were provided.");
        }

        _context.PropertyImages.AddRange(createdImages);

        var allImages = _context.PropertyImages
            .Where(i => i.PropertyId == property.Id)
            .ToList();
        NormalizeImageOrdering(allImages);

        await _context.SaveChangesAsync();
        return Ok(createdImages.OrderBy(i => i.SortOrder).ToList());
    }

    [Authorize]
    [HttpDelete("my-images")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.PropertyImages>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IEnumerable<Get.PropertyImages>> DeleteMyImages([FromBody] string[] imageIds)
    {
        if (imageIds == null || imageIds.Length == 0)
        {
            return BadRequest("At least one image ID is required.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var parsedIds = new List<Guid>();
        foreach (var imageId in imageIds)
        {
            if (!Guid.TryParse(imageId, out var parsedId))
            {
                return BadRequest($"Invalid image ID format: {imageId}");
            }

            parsedIds.Add(parsedId);
        }

        var imagesToDelete = _context.PropertyImages
            .Where(i => i.PropertyId == property.Id && parsedIds.Contains(i.Id))
            .ToList();

        if (imagesToDelete.Count != parsedIds.Count)
        {
            return BadRequest("One or more images were not found.");
        }

        var uploadRootPath = _configuration["Uploads:RootPath"];
        if (string.IsNullOrWhiteSpace(uploadRootPath))
        {
            uploadRootPath = Path.Combine("www", "rezervacie-images");
        }

        foreach (var image in imagesToDelete)
        {
            if (!string.IsNullOrWhiteSpace(image.ImageUrl) && image.ImageUrl.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
            {
                var relativePath = image.ImageUrl["/images/".Length..]
                    .Replace('/', Path.DirectorySeparatorChar)
                    .TrimStart(Path.DirectorySeparatorChar);
                var absolutePath = Path.Combine(uploadRootPath, relativePath);

                if (System.IO.File.Exists(absolutePath))
                {
                    System.IO.File.Delete(absolutePath);
                }
            }
        }

        _context.PropertyImages.RemoveRange(imagesToDelete);

        var remainingImages = _context.PropertyImages
            .Where(i => i.PropertyId == property.Id)
            .ToList();
        NormalizeImageOrdering(remainingImages);

        _context.SaveChanges();
        return Ok(remainingImages.OrderBy(i => i.SortOrder).ToList());
    }

    [Authorize]
    [HttpPatch("my-images")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.PropertyImages>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<Get.PropertyImages>>> PatchMyImagesMultipart([FromForm] Patch.PatchMyImagesFormRequest formData)
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = _context.Properties.FirstOrDefault(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("You do not have a property yet.");
        }

        var createdImages = new List<Tables.PropertyImages>();
        if (formData.Images is { Length: > 0 })
        {
            createdImages = await SaveImagesAsync(ownerId, property.Id, formData.Images);
            if (createdImages.Count > 0)
            {
                _context.PropertyImages.AddRange(createdImages);
            }
        }

        if (!string.IsNullOrWhiteSpace(formData.Patch))
        {
            Patch.PatchMyImageRequest[]? patch;
            try
            {
                patch = JsonSerializer.Deserialize<Patch.PatchMyImageRequest[]>(formData.Patch, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException)
            {
                return BadRequest("Invalid patch payload format.");
            }

            if (patch != null)
            {
                var images = _context.PropertyImages.Where(i => i.PropertyId == property.Id).ToList();
                foreach (var patchImage in patch)
                {
                    var image = images.FirstOrDefault(i => i.Id.ToString() == patchImage.Id);
                    if (image == null)
                    {
                        return BadRequest($"Image with ID {patchImage.Id} not found.");
                    }

                    if (patchImage.ImageUrl is not null && patchImage.ImageUrl != image.ImageUrl)
                    {
                        image.ImageUrl = patchImage.ImageUrl;
                    }

                    if (patchImage.IsPrimary.HasValue && patchImage.IsPrimary.Value != image.IsPrimary)
                    {
                        image.IsPrimary = patchImage.IsPrimary.Value;
                    }

                    if (patchImage.SortOrder.HasValue && patchImage.SortOrder.Value != image.SortOrder)
                    {
                        image.SortOrder = patchImage.SortOrder.Value;
                    }
                }
            }
        }

        if ((formData.Images == null || formData.Images.Length == 0) && string.IsNullOrWhiteSpace(formData.Patch))
        {
            return BadRequest("At least one field must be provided for update.");
        }

        var normalizedImages = _context.PropertyImages
            .Where(i => i.PropertyId == property.Id)
            .ToList();
        NormalizeImageOrdering(normalizedImages);

        await _context.SaveChangesAsync();
        return Ok(normalizedImages.OrderBy(i => i.SortOrder).ToList());
    }

}