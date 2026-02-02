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
    public ReservationsController(ApplicationDbContext context)
    {
        this.db = context;
    }

    private async Task<string> SlugToId(string slug)
    {
        string OwnerId = await db.Properties
            .Where(p => p.Slug == slug)
            .Select(p => p.Id)
            .FirstOrDefaultAsync();
        return OwnerId;
    }

    [HttpGet("{slug}/GetReservations", Name = "GetReservations")]
    public async Task<ActionResult<IEnumerable<ReservationData>>> GetReservations(string slug)
    {
        string Id = await SlugToId(slug);
        if (Id == null)
        {
            return NotFound("Property not found.");
        }

        var reservations = await db.Reservations
            .Where(r => r.PropertyId == Id)
            .Select(r => new ReservationData
            {
                Id = r.Id,
                StartDate = r.CheckIn,
                EndDate = r.CheckOut,
                // SpacesUsed = r.SpacesUsed
            })
            .ToListAsync();
        return Ok(reservations);
    }
}