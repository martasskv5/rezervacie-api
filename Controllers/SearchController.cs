using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Services;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Tables = Rezervacie.Api.Models.Tables;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Patch = Rezervacie.Api.Models.DTOs.Patch;
using Post = Rezervacie.Api.Models.DTOs.Post;
using Delete = Rezervacie.Api.Models.DTOs.Delete;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class SearchController : ControllerBase
{
    private readonly ApplicationDbContext db;
    private readonly ILogger<SearchController> _logger;
    private readonly IConfiguration _configuration;

    public SearchController(ApplicationDbContext db, ILogger<SearchController> logger, IConfiguration configuration)
    {
        this.db = db;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<ActionResult> Get([FromQuery] Get.SearchRequest request)
    {
        try
        {
            var query = db.Properties.AsNoTracking().Where(p => p.IsActive);

            if (!string.IsNullOrWhiteSpace(request.Destination))
            {
                var dest = request.Destination.Trim();
                query = query.Where(p => EF.Functions.ILike(p.City, $"%{dest}%")
                                         || EF.Functions.ILike(p.Title, $"%{dest}%")
                                         || EF.Functions.ILike(p.Description, $"%{dest}%"));
            }

            var total = await query.CountAsync();

            var items = await query
                .OrderBy(p => p.PricePerNight)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(p => new {
                    id = p.Id,
                    slug = p.Slug ?? p.Id.ToString(),
                    title = p.Title,
                    city = p.City,
                    address = p.Address,
                    pricePerNight = p.PricePerNight,
                    maxGuests = p.MaxGuests,
                    imageUrl = db.PropertyImages
                        .Where(img => img.PropertyId == p.Id && img.IsPrimary)
                        .Select(img => img.ImageUrl)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return Ok(new { totalCount = total, items });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while searching properties");
            return StatusCode(500, "An error occurred while searching");
        }
    }
}