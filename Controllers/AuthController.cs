using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;

namespace Rezervacie.Api.Controllers;

[ApiController]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AuthController> _logger;
    private readonly IConfiguration _configuration;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        ILogger<AuthController> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpPost("/register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            return BadRequest(new { message = "Používateľ s týmto e-mailom už existuje." });
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            Name = request.Name,
            EmailConfirmed = false
        };

        var result = await _userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description).ToList();
            return BadRequest(new { message = "Registrácia zlyhala.", errors });
        }

        _logger.LogInformation("User {Email} registered successfully with name {Name}", request.Email, request.Name);

        // Send confirmation email
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var baseUrl = _configuration["Email:BaseUrl"] ?? $"{Request.Scheme}://{Request.Host}";
        
        // Create confirmation link
        var confirmationLink = $"{baseUrl}/api/EmailConfirmation/confirm?userId={Uri.EscapeDataString(user.Id)}&code={Uri.EscapeDataString(code)}";

        // Send email via the IEmailSender service
        var emailSender = HttpContext.RequestServices.GetRequiredService<IEmailSender<ApplicationUser>>();
        await emailSender.SendConfirmationLinkAsync(user, user.Email, confirmationLink);

        return Ok(new
        {
            message = "Registrácia úspešná. Skontrolujte svoj e-mail pre potvrdenie účtu.",
            userId = user.Id,
            email = user.Email,
            name = user.Name
        });
    }
}
