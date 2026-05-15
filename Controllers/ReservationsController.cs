using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Globalization;
using System.Security.Claims;
using System.Text;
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
    private readonly IConfiguration _configuration;
    private const int ReservationCancellationValidityHours = 24;

    public ReservationsController(
        ApplicationDbContext context,
        EmailSender emailSender,
        IConfiguration configuration,
        ILogger<ReservationsController> logger)
    {
        db = context;
        _context = context;
        this.emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    private string BuildReservationCancellationLink(Guid reservationId, DateTime createdAtUtc)
    {
        var cancellationBaseUrl = _configuration["Email:ReservationCancellationBaseUrl"]
            ?? _configuration["Email:ApiBaseUrl"]
            ?? _configuration["Email:BaseUrl"]
            ?? "http://localhost:7210";

        var expiresAtUnix = new DateTimeOffset(createdAtUtc.AddHours(ReservationCancellationValidityHours)).ToUnixTimeSeconds();
        var signature = ComputeCancellationSignature(reservationId, expiresAtUnix);

        return $"{cancellationBaseUrl.TrimEnd('/')}/Reservations/cancel?reservationId={reservationId}&expires={expiresAtUnix}&token={Uri.EscapeDataString(signature)}";
    }

    private string ComputeCancellationSignature(Guid reservationId, long expiresAtUnix)
    {
        var signingSecret = _configuration["Email:ReservationCancellationSecret"]
            ?? _configuration["JWT:Secret"]
            ?? throw new InvalidOperationException("Missing reservation cancellation signing secret.");

        var payload = $"{reservationId:N}:{expiresAtUnix}";
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var secretBytes = Encoding.UTF8.GetBytes(signingSecret);

        using var hmac = new HMACSHA256(secretBytes);
        var hash = hmac.ComputeHash(payloadBytes);
        return WebEncoders.Base64UrlEncode(hash);
    }

    private bool IsCancellationSignatureValid(Guid reservationId, long expiresAtUnix, string token)
    {
        var expectedSignature = ComputeCancellationSignature(reservationId, expiresAtUnix);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedSignature);
        var providedBytes = Encoding.UTF8.GetBytes(token);

        return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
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
            .Where(r => r.Status != "Cancelled")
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
            .Where(r => r.Status != "Cancelled")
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

        var cancellationLink = BuildReservationCancellationLink(reservation.Id, reservation.CreatedAt);

        try
        {
            await emailSender.SendReservationCreatedGuestEmailAsync(
                request.GuestEmail,
                property.Title,
                checkIn,
                checkOut,
                cancellationLink);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send guest reservation created email for reservation {ReservationId}", reservation.Id);
        }

        try
        {
            var owner = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == property.OwnerId);

            if (!string.IsNullOrWhiteSpace(owner?.Email))
            {
                await emailSender.SendReservationCreatedOwnerEmailAsync(
                    owner.Email,
                    property.Title,
                    request.GuestName,
                    request.GuestEmail,
                    checkIn,
                    checkOut,
                    request.SpacesUsed,
                    reservation.TotalPrice);
            }
            else
            {
                _logger.LogWarning("Owner email missing for property {PropertyId}. OwnerId: {OwnerId}", property.Id, property.OwnerId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send owner reservation created email for reservation {ReservationId}", reservation.Id);
        }

        return CreatedAtRoute("GetReservations", new { slug }, reservation);
    }

    [AllowAnonymous]
    [HttpGet("cancel", Name = "CancelReservationByLink")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CancelReservationByLink(
        [FromQuery] string reservationId,
        [FromQuery] long expires,
        [FromQuery] string token)
    {
        if (!Guid.TryParse(reservationId, out var parsedReservationId))
        {
            return BadRequest("Invalid reservation ID format.");
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return BadRequest("Missing cancellation token.");
        }

        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expires)
        {
            return BadRequest("Cancellation link has expired.");
        }

        if (!IsCancellationSignatureValid(parsedReservationId, expires, token))
        {
            return BadRequest("Invalid cancellation token.");
        }

        var reservation = await db.Reservations.FindAsync(parsedReservationId);
        if (reservation == null)
        {
            return NotFound("Reservation not found.");
        }

        if (DateTime.UtcNow > reservation.CreatedAt.AddHours(ReservationCancellationValidityHours))
        {
            return BadRequest("Reservation can be cancelled only within 24 hours from creation.");
        }

        if (reservation.Status == "Cancelled")
        {
            return Content("Reservation is already cancelled.", "text/plain");
        }

        reservation.Status = "Cancelled";
        await db.SaveChangesAsync();

        try
        {
            var property = await db.Properties.FindAsync(reservation.PropertyId);
            if (property != null)
            {
                await emailSender.SendReservationDeletedEmailAsync(
                    reservation.GuestEmail,
                    property.Title,
                    reservation.CheckIn,
                    reservation.CheckOut,
                    "Rezervacia bola zrusena klientom cez odkaz v e-maile.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send reservation cancellation confirmation email for reservation {ReservationId}", reservation.Id);
        }

        return Content("Reservation was cancelled successfully.", "text/plain");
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
            .Where(r => r.Status != "Blocked")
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
                reservation.GuestEmail,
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
                reservation.GuestEmail,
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

    [Authorize]
    [HttpGet("block", Name = "GetBlockedDates")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(Get.BlockData))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Get.BlockData>> GetBlockedDates()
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

        var blockedDates = await db.Reservations
            .Where(r => r.PropertyId == property.Id && r.Status == "Blocked")
            .Select(r => new Get.BlockData(
                r.Id.ToString(),
                r.CheckIn,
                r.CheckOut
            ))
            .ToListAsync();

        return Ok(blockedDates);
    }

    [Authorize]
    [HttpPost("block", Name = "BlockDates")]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(Tables.Reservations))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> BlockDates([FromBody] Post.BlockDatesRequest request)
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = await db.Properties.FirstOrDefaultAsync(p => p.OwnerId == ownerId);
        if (property == null)
        {
            return NotFound("Property not found or you do not have permission to block dates for this property.");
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

        if (checkIn >= checkOut)
        {
            return BadRequest("Check-in date must be before check-out date.");
        }

        var overlappingReservations = await db.Reservations
            .Where(r => r.PropertyId == property.Id)
            .Where(r => r.Status != "Cancelled")
            .Where(r => r.CheckIn < checkOut && r.CheckOut > checkIn)
            .ToListAsync();

        if (overlappingReservations.Any())
        {
            return BadRequest("Cannot block dates that overlap with existing reservations.");
        }

        var blockReservation = new Tables.Reservations
        {
            Id = Guid.NewGuid(),
            PropertyId = property.Id,
            GuestName = "Blocked Dates",
            GuestEmail = "block@rezervacie.local",
            CheckIn = checkIn,
            CheckOut = checkOut,
            SpacesUsed = property.MaxGuests,
            TotalPrice = 0m,
            Status = "Blocked",
            CreatedAt = DateTime.UtcNow
        };

        db.Reservations.Add(blockReservation);
        await db.SaveChangesAsync();

        return CreatedAtRoute("GetMyReservations", null, blockReservation);
    }

    [Authorize]
    [HttpDelete("block/{id}", Name = "UnblockDates")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UnblockDates(string id)
    {
        if (!Guid.TryParse(id, out Guid blockId))
        {
            return BadRequest("Invalid block ID format.");
        }

        var blockReservation = await db.Reservations.FindAsync(blockId);
        if (blockReservation == null || blockReservation.Status != "Blocked")
        {
            return NotFound("Blocked reservation not found.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = await db.Properties.FindAsync(blockReservation.PropertyId);
        if (property == null || property.OwnerId != ownerId)
        {
            return Unauthorized("You are not authorized to unblock these dates.");
        }

        db.Reservations.Remove(blockReservation);
        await db.SaveChangesAsync();

        return NoContent();
    }

    [Authorize]
    [HttpPatch("block/{id}", Name = "UpdateBlockedDates")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateBlockedDates(string id, [FromBody] Patch.UpdateBlockedDatesRequest request)
    {
        if (!Guid.TryParse(id, out Guid blockId))
        {
            return BadRequest("Invalid block ID format.");
        }

        var blockReservation = await db.Reservations.FindAsync(blockId);
        if (blockReservation == null || blockReservation.Status != "Blocked")
        {
            return NotFound("Blocked reservation not found.");
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Unauthorized("User ID claim is missing.");
        }

        var property = await db.Properties.FindAsync(blockReservation.PropertyId);
        if (property == null || property.OwnerId != ownerId)
        {
            return Unauthorized("You are not authorized to update these blocked dates.");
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

        if (checkIn >= checkOut)
        {
            return BadRequest("Check-in date must be before check-out date.");
        }

        var overlappingReservations = await db.Reservations
            .Where(r => r.PropertyId == property.Id)
            .Where(r => r.Status != "Cancelled")
            .Where(r => r.Id != blockId) // Exclude the current block
            .Where(r => r.CheckIn < checkOut && r.CheckOut > checkIn)
            .ToListAsync();

        if (overlappingReservations.Any())
        {
            return BadRequest("Cannot update to dates that overlap with existing reservations.");
        }

        blockReservation.CheckIn = checkIn;
        blockReservation.CheckOut = checkOut;
        await db.SaveChangesAsync();

        return Ok(blockReservation);
    }
}