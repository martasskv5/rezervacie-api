using Microsoft.AspNetCore.Identity;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Models;
using Tables = Rezervacie.Api.Models.Tables;
using Roles = Rezervacie.Api.Constants.Roles;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Post = Rezervacie.Api.Models.DTOs.Post;
using Patch = Rezervacie.Api.Models.DTOs.Patch;
using Delete = Rezervacie.Api.Models.DTOs.Delete;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize(Roles = Roles.Admin)]
public class AdminController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DataController> _logger;
    private readonly IConfiguration _configuration;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminController(ApplicationDbContext context, ILogger<DataController> logger, IConfiguration configuration, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
        _userManager = userManager;
    }

    [HttpGet("allUsers")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<Get.Users>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<Get.Users>>> GetAllUsers()
    {
        var users = _context.Users.ToList();

        var userDtos = new List<Get.Users>();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "NoRole";

            userDtos.Add(new Get.Users(
                Id: user.Id,
                UserName: user.Name,
                Email: user.Email,
                Role: role,
                PropertySlug: _context.Properties.FirstOrDefault(p => p.OwnerId == user.Id)?.Slug ?? "NoProperty"
            ));
        }

        return Ok(userDtos);
    }
}