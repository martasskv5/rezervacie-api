using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Data;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System.Text.RegularExpressions;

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
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<ReservationData>>> GetReservations(string slug)
    {
        Guid? Id = Slug2Id(slug);
        if (Id == null)
        {
            return NotFound("Property not found.");
        }

        var reservations = await db.Reservations
            .Where(r => r.PropertyId == Id)
            .Where(r => r.CheckOut > DateTime.UtcNow) // Only future reservations
            .Select(r => new ReservationData
            {
                Id = r.Id.ToString(),
                StartDate = r.CheckIn,
                EndDate = r.CheckOut,
                SpacesUsed = r.SpacesUsed
            })
            .ToListAsync();
        return Ok(reservations);
    }
}