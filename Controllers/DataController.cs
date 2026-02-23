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

    // [HttpGet("amenities")]
    // public IActionResult GetAmenities()
    // {
    //     var amenities = _context.Amenities.ToList();
    //     return Ok(amenities);
    // }

    [HttpGet("{slug}/properties")]
    public IActionResult GetProperties(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return BadRequest("Slug parameter is required.");
        }

        var properties = _context.Properties.ToList();
        
        properties = [.. properties.Where(p => p.Slug == slug)];
        return Ok(properties);
    }
}