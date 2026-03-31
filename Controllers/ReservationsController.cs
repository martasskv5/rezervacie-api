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
using Post = Rezervacie.Api.Models.DTOs.Post;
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

    [HttpPost("{slug}/create", Name = "CreateReservation")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CreateReservation(string slug, [FromBody] Post.CreateReservationRequest request)
    {
        Guid? Id = Slug2Id(slug);
        if (Id == null)        {
            return NotFound("Property not found.");
        }

        if (!DateTime.TryParse(request.CheckIn, out DateTime checkIn) ||
            !DateTime.TryParse(request.CheckOut, out DateTime checkOut))
        {
            return BadRequest("Invalid date format. Use ISO 8601 format (e.g., 2024-12-31).");
        }

        // Check if the date range is valid
        if (checkIn >= checkOut)
        {            
            return BadRequest("Check-in date must be before check-out date.");
        }

        // Check if there are enough spaces available for the requested date range
        var overlappingReservations = await db.Reservations
            .Where(r => r.PropertyId == Id)
            .Where(r => r.CheckIn < checkOut && r.CheckOut > checkIn)
            .ToListAsync();
        int spacesUsed = overlappingReservations.Sum(r => r.SpacesUsed);
        var property = await db.Properties.FindAsync(Id);
        if (property == null) return NotFound("Property not found.");

        if (spacesUsed + request.SpacesUsed > property.MaxGuests)
        {
            return BadRequest("Not enough spaces available for the selected date range.");
        }

        var reservation = new Tables.Reservations
        {
            Id = Guid.NewGuid(),
            PropertyId = Id.Value,
            GuestName = request.GuestName,
            GuestEmail = request.GuestEmail,
            CheckIn = checkIn,
            CheckOut = checkOut,
            SpacesUsed = request.SpacesUsed,
            TotalPrice = (decimal)(checkOut - checkIn).TotalDays * property.PricePerNight * request.SpacesUsed,
            Status = "Confirmed",
            CreatedAt = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return CreatedAtRoute("GetReservation", new { id = reservation.Id }, reservation);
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