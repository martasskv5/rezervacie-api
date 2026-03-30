using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System.Text.RegularExpressions;
using System.Security.Claims;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Tables = Rezervacie.Api.Models.Tables;
using Patch = Rezervacie.Api.Models.DTOs.Patch;
using Microsoft.AspNetCore.Authorization;

namespace Rezervacie.Api.Controllers;

[ApiController]
[Route("[controller]")]
public class ReservationsController : ControllerBase
{
    private readonly ApplicationDbContext db;
    private readonly ApplicationDbContext _context;
    public ReservationsController(ApplicationDbContext context)
    {
        db = context;
        _context = context;
    }

    Guid? Slug2Id(string slug)
    {
        var property = _context.Properties.FirstOrDefault(p => p.Slug == slug);
        return property?.Id;
    }

    [HttpGet("{slug}", Name = "GetReservations")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Get.ReservationData>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<Get.ReservationData>>> GetReservations(string slug)
    {
        Guid? Id = Slug2Id(slug);
        if (Id == null)
        {
            return NotFound("Property not found.");
        }

        var reservations = await db.Reservations
            .Where(r => r.PropertyId == Id)
            .Where(r => r.CheckOut > DateTime.UtcNow) // Only future reservations
            .Select(r => new Get.ReservationData(
                r.Id.ToString(),
                r.CheckIn,
                r.CheckOut,
                r.SpacesUsed
            ))
            .ToListAsync();
        return Ok(reservations);
    }

    [Authorize]
    [HttpGet("my-reservations", Name = "GetMyReservations")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<Tables.Reservations>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<Get.ReservationData>>> GetMyReservations()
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

        var reservations = await db.Reservations
            .Where(r => r.PropertyId == property.Id)
            .Select(r => new Get.AllReservations(
                r.Id.ToString(),
                r.PropertyId.ToString(),
                r.GuestName,
                r.GuestEmail,
                r.CheckIn,
                r.CheckOut,
                r.TotalPrice,
                r.Status,
                r.CreatedAt,
                r.SpacesUsed
            ))
            .ToListAsync();
        return Ok(reservations);
    }
}