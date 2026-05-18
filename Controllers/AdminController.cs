using Microsoft.AspNetCore.Identity;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Models;
using Rezervacie.Api.Services;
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
    private readonly EmailSender emailSender;

    public AdminController(ApplicationDbContext context, ILogger<DataController> logger, IConfiguration configuration, UserManager<ApplicationUser> userManager, EmailSender emailSender)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
        _userManager = userManager;
        this.emailSender = emailSender;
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

    [HttpDelete("deleteUser/{userId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return NotFound();
        }

        // Check if the user isnt trying to delete themselves
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (currentUserId == userId)
        {
            var message = "Users cannot delete their own account.";
            var sanitizedMessage = message.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            _logger.LogWarning(sanitizedMessage);
            return BadRequest(message);
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Error deleting user");
        }
        // Send email notification about account deletion
        try
        {
            await emailSender.SendUserDeletedEmailAsync(user.Email);
            var sanitizedMessage = $"Account deletion email sent to {user.Email}".Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            _logger.LogInformation(sanitizedMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send account deletion email to {Email}", user.Email);
        }

        return Ok();
    }

    [HttpPatch("editUser/{userId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EditUser(string userId, [FromBody] Patch.EditUserRequest userDto)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return NotFound();
        }

        user.Name = userDto.UserName;
        user.Email = userDto.Email;
        var currentRoles = await _userManager.GetRolesAsync(user);
        if (userDto.Role != null && !currentRoles.Contains(userDto.Role))
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, userDto.Role);
        }

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Error updating user");
        }

        return Ok();
    }
}