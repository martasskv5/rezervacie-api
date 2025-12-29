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


    [HttpGet("{userName}/GetReservations", Name = "GetReservations")]
    public async Task<ActionResult<IEnumerable<ReservationData>>> GetReservations(string userName)
    {
        if (!Regex.IsMatch(userName, "^[A-Za-z0-9_-]+$"))
        {
            return BadRequest("Invalid user name.");
        }

        // Target table name pattern: r-{username}-Reservations (with quotes for hyphens)
        var tableName = $"\"r-{userName}-Reservations\"";
        var sql = $"SELECT \"Start\", \"End\", \"Spaces\" FROM {tableName} WHERE \"End\" >= @today ORDER BY \"Start\"";

        var results = new List<ReservationData>();

        await using var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var todayParam = command.CreateParameter();
        todayParam.ParameterName = "@today";
        todayParam.Value = DateTime.UtcNow.Date;
        command.Parameters.Add(todayParam);

        try
        {
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                results.Add(new ReservationData
                {
                    StartDate = reader.GetDateTime(0),
                    EndDate = reader.GetDateTime(1),
                    SpacesUsed = reader.GetInt32(2)
                });
            }
        }
        catch (DbException ex) when (ex.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase))
        {
            return NotFound($"Reservation table for user '{userName}' not found.");
        }

        if (results.Count == 0)
        {
            return NotFound();
        }

        return Ok(results);
    }
}