using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class EmailConfirmationController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<EmailConfirmationController> _logger;
    private readonly IConfiguration _configuration;

    public EmailConfirmationController(
        UserManager<ApplicationUser> userManager,
        ILogger<EmailConfirmationController> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet("confirm")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string userId, [FromQuery] string code)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            _logger.LogWarning("Email confirmation failed: Missing userId or code");
            return BadRequest("Neplatný odkaz na potvrdenie e-mailu.");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            _logger.LogWarning("Email confirmation failed: User {UserId} not found", userId);
            return NotFound("Používateľ nebol najdený.");
        }

        _logger.LogInformation("Attempting to confirm email for user {UserId}", userId);
        
        // Use the code directly - ASP.NET automatically URL decodes query parameters
        var result = await _userManager.ConfirmEmailAsync(user, code);
        
        if (result.Succeeded)
        {
            _logger.LogInformation("Email confirmed successfully for user {UserId}", userId);
            
            // Get redirect URL from configuration or use default
            var redirectUrl = _configuration["Email:ConfirmationSuccessUrl"] ?? "https://localhost:4200/login?confirmed=true";
            
            return Redirect(redirectUrl);
        }

        var errors = string.Join(", ", result.Errors.Select(e => e.Description));
        _logger.LogError("Email confirmation failed for user {UserId}: {Errors}", userId, errors);
        
        return BadRequest($"Potvrdenie e-mailu zlyhalo: {errors}");
    }
}
