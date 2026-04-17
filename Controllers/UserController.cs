using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Constants;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class UserController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<UserController> _logger;
    // private readonly ITokenService _tokenService; // new code
    // private readonly AuthDbContext _context; // new code

    public UserController(UserManager<ApplicationUser> userManager,
                 RoleManager<IdentityRole> roleManager,
                 ILogger<UserController> logger
                //  ITokenService tokenService, AuthDbContext context;
                 )
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
        // _tokenService = tokenService;  // new code
        // _context = context; // new code

    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("role")]
    public async Task<IActionResult> SetUserRole(ChangeRoleModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Role))
        {
            return BadRequest("Email and Role are required.");
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            return NotFound("User not found.");
        }

        // ensure role exists
        if (!await _roleManager.RoleExistsAsync(model.Role))
        {
            var createRoleResult = await _roleManager.CreateAsync(new IdentityRole(model.Role));
            if (!createRoleResult.Succeeded)
            {
                var errors = string.Join(",", createRoleResult.Errors.Select(e => e.Description));
                return StatusCode(StatusCodes.Status500InternalServerError, $"Failed to create role: {errors}");
            }
        }

        // replace existing roles with the new one
        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Any())
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                var errors = string.Join(",", removeResult.Errors.Select(e => e.Description));
                return StatusCode(StatusCodes.Status500InternalServerError, $"Failed to remove existing roles: {errors}");
            }
        }

        var addResult = await _userManager.AddToRoleAsync(user, model.Role);
        if (!addResult.Succeeded)
        {
            var errors = string.Join(",", addResult.Errors.Select(e => e.Description));
            return StatusCode(StatusCodes.Status500InternalServerError, $"Failed to assign role: {errors}");
        }

        return Ok($"Role for {model.Email} set to {model.Role}.");
    }
}