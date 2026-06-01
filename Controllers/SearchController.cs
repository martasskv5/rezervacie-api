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
using System.Globalization;
using System.Text;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class SearchController : ControllerBase
{
    private const string SearchSourceCharacters = "áäčďéíĺľňóôŕšťúýžÁÄČĎÉÍĹĽŇÓÔŔŠŤÚÝŽ";
    private const string SearchTargetCharacters = "aacdeillnoorstuyzAACDEILLNOORSTUYZ";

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
                var dest = NormalizeSearchText(request.Destination);
                var pattern = $"%{dest}%";

                query = query.Where(p =>
                    EF.Functions.Like(
                        ApplicationDbContext.Translate(p.City.ToLower(), SearchSourceCharacters, SearchTargetCharacters),
                        pattern)
                    || EF.Functions.Like(
                        ApplicationDbContext.Translate(p.Title.ToLower(), SearchSourceCharacters, SearchTargetCharacters),
                        pattern)
                    || EF.Functions.Like(
                        ApplicationDbContext.Translate(p.Description.ToLower(), SearchSourceCharacters, SearchTargetCharacters),
                        pattern));
            }

            var hasGuestFilters = Request.Query.ContainsKey("adults") || Request.Query.ContainsKey("children");
            if (hasGuestFilters && request.Adults + request.Children > 0)
            {
                var guestCount = request.Adults + request.Children;
                query = query.Where(p => p.MaxGuests >= guestCount);
            }

            if (request.CheckIn.HasValue && request.CheckOut.HasValue)
            {
                var checkIn = request.CheckIn.Value.Date;
                var checkOut = request.CheckOut.Value.Date;

                if (checkIn >= checkOut)
                {
                    return BadRequest("Check-out must be later than check-in.");
                }

                query = query.Where(p => !db.Reservations.Any(r => r.PropertyId == p.Id
                        && r.Status != "Cancelled"
                        && r.CheckIn < checkOut
                        && r.CheckOut > checkIn)
                    && !db.AvailabilityOverrides.Any(o => o.PropertyId == p.Id
                        && o.StartDate < checkOut
                        && o.EndDate > checkIn));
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
                        .Where(img => img.PropertyId == p.Id)
                        .OrderByDescending(img => img.IsPrimary)
                        .ThenBy(img => img.SortOrder)
                        .ThenBy(img => img.Id)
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

    private static string NormalizeSearchText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}