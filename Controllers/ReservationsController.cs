using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models;
using Rezervacie.Api.Services;
using Tables = Rezervacie.Api.Models.Tables;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Patch = Rezervacie.Api.Models.DTOs.Patch;
using Post = Rezervacie.Api.Models.DTOs.Post;
using Delete = Rezervacie.Api.Models.DTOs.Delete;

namespace Rezervacie.Api.Controllers;

[ApiController]
[Route("[controller]")]
public class ReservationsController : ControllerBase
{
    private readonly ApplicationDbContext db;
    private readonly ApplicationDbContext _context;
    private readonly EmailSender emailSender;
    private readonly ILogger<ReservationsController> _logger;

    public ReservationsController(
        ApplicationDbContext context,
        EmailSender emailSender,
        ILogger<ReservationsController> logger)
    {
        db = context;
        _context = context;
        this.emailSender = emailSender;
        _logger = logger;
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

        if (!DateTimeOffset.TryParse(
                request.CheckIn,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset checkInOffset) ||
            !DateTimeOffset.TryParse(
                request.CheckOut,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset checkOutOffset))
        {
            return BadRequest("Invalid date format. Use ISO 8601 format (e.g., 2024-12-31).");
        }

        var checkIn = checkInOffset.UtcDateTime;
        var checkOut = checkOutOffset.UtcDateTime;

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
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        await emailSender.SendSuccessfulReservationEmailAsync(
            request.GuestEmail,
            property.Title,
            checkIn,
            checkOut);

        return CreatedAtRoute("GetReservations", new { slug }, reservation);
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

    [Authorize]
    [HttpPatch("{id}/status", Name = "UpdateReservationStatus")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateReservationStatus(string id, [FromBody] Patch.UpdateReservationStatusRequest request)
    {
        if (!Guid.TryParse(id, out Guid reservationId))
        {
            return BadRequest("Invalid reservation ID format.");
        }

        if (string.IsNullOrEmpty(request.Status))
        {
            return BadRequest("Status is required.");
        }

        var reservation = await db.Reservations.FindAsync(reservationId);
        if (reservation == null)
        {
            return NotFound("Reservation not found.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = await db.Properties.FindAsync(reservation.PropertyId);
        if (property == null || property.OwnerId != ownerId)
        {
            return Unauthorized("You are not authorized to update this reservation.");
        }

        reservation.Status = request.Status;
        await db.SaveChangesAsync();

        try
        {
            await emailSender.SendReservationStatusChangedEmailAsync(
                reservation.GuestName,
                property.Title,
                reservation.CheckIn,
                reservation.CheckOut,
                reservation.Status);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send reservation status update email for reservation {ReservationId}",
                reservation.Id);
        }

        return Ok(reservation);
    }

    [Authorize]
    [HttpDelete("{id}", Name = "DeleteReservation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteReservation(string id, Delete.DeleteReservation request)
    {
        if (!Guid.TryParse(id, out Guid reservationId))
        {
            return BadRequest("Invalid reservation ID format.");
        }

        var reservation = await db.Reservations.FindAsync(reservationId);
        if (reservation == null)
        {
            return NotFound("Reservation not found.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = await db.Properties.FindAsync(reservation.PropertyId);
        if (property == null || property.OwnerId != ownerId)
        {
            return Unauthorized("You are not authorized to delete this reservation.");
        }

        var deleteMessage = string.IsNullOrWhiteSpace(request.Message)
            ? "Rezervacia bola odstranena majitelom nehnutelnosti."
            : request.Message;

        try
        {
            await emailSender.SendReservationDeletedEmailAsync(
                reservation.GuestName,
                property.Title,
                reservation.CheckIn,
                reservation.CheckOut,
                deleteMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send reservation deletion email for reservation {ReservationId}",
                reservation.Id);
        }

        db.Reservations.Remove(reservation);
        await db.SaveChangesAsync();

        return NoContent();
    }
}