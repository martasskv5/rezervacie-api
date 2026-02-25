using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;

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
}