using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Rezervacie.Api.Models;
using System.Text;
using System.Text.Json;

namespace Rezervacie.Api.Services;

public class EmailSender : IEmailSender<ApplicationUser>
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<EmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink)
    {
        _logger.LogInformation("Original confirmation link: {Link}", confirmationLink);
        
        // Decode HTML entities first (e.g., &amp; -> &)
        var decodedLink = System.Net.WebUtility.HtmlDecode(confirmationLink);
        _logger.LogInformation("Decoded confirmation link: {Link}", decodedLink);
        
        // Parse the confirmation link to extract userId and code
        var uri = new Uri(decodedLink);
        var queryParams = QueryHelpers.ParseQuery(uri.Query);
        
        if (!queryParams.TryGetValue("userId", out var userIdValue) || 
            !queryParams.TryGetValue("code", out var codeValue))
        {
            _logger.LogError("Failed to parse userId or code from confirmation link");
            throw new InvalidOperationException("Invalid confirmation link format");
        }
        
        var userId = userIdValue.ToString();
        var code = codeValue.ToString();
        
        // Build our custom confirmation link pointing to our GET endpoint
        var baseUrl = _configuration["Email:BaseUrl"] ?? $"{uri.Scheme}://{uri.Authority}";
        var customLink = $"{baseUrl}/EmailConfirmation/confirm?userId={Uri.EscapeDataString(userId)}&code={Uri.EscapeDataString(code)}";
        
        _logger.LogInformation("Custom confirmation link: {Link}", customLink);
        
        var subject = "Potvrdenie registrácie";
        
        // HTML encode the link for safe display in email
        // var htmlEncodedLink = System.Net.WebUtility.HtmlEncode(customLink);
        
        var htmlMessage = $@"
            <html>
            <body>
                <h2>Vitajte v systéme rezervácií!</h2>
                <p>Dobrý deň {email},</p>
                <p>Ďakujeme za registráciu. Pre dokončenie registrácie kliknite na nasledujúci odkaz:</p>
                <p><a href=""{customLink}"">Potvrdiť e-mail</a></p>
                <p>Alebo skopírujte tento odkaz do prehliadača:</p>
                <p>{customLink}</p>
                <br/>
                <p>S pozdravom,<br/>Tím rezervácií</p>
            </body>
            </html>
        ";

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
    {
        var subject = "Obnovenie hesla";
        var htmlMessage = $@"
            <html>
            <body>
                <h2>Obnovenie hesla</h2>
                <p>Dobrý deň {email},</p>
                <p>Obdržali sme požiadavku na obnovenie hesla. Pre obnovenie hesla kliknite na nasledujúci odkaz:</p>
                <p><a href='{resetLink}'>Obnoviť heslo</a></p>
                <p>Alebo skopírujte tento odkaz do prehliadača:</p>
                <p>{resetLink}</p>
                <p>Ak ste nepožiadali o obnovenie hesla, ignorujte tento e-mail.</p>
                <br/>
                <p>S pozdravom,<br/>Tím rezervácií</p>
            </body>
            </html>
        ";

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode)
    {
        var resetBaseUrl = _configuration["Email:PasswordResetUrl"] ?? "http://localhost:4200/auth/reset-password";

        var resetLink = $"{resetBaseUrl}?email={Uri.EscapeDataString(email)}&code={Uri.EscapeDataString(resetCode)}";

        var subject = "Kód na obnovenie hesla";
        var htmlMessage = $@"
            <html>
            <body>
                <h2>Kód na obnovenie hesla</h2>
                <p>Dobrý deň {email},</p>
                <p>Pre obnovenie hesla kliknite na nasledujúci odkaz:</p>
                <p><a href='{resetLink}'>Obnoviť heslo</a></p>
                <p>Alebo skopírujte tento odkaz do prehliadača:</p>
                <p>{resetLink}</p>
                <p>Ak ste nepožiadali o obnovenie hesla, ignorujte tento e-mail.</p>
                <br/>
                <p>S pozdravom,<br/>Tím rezervácií</p>
            </body>
            </html>
        ";

        await SendEmailAsync(email, subject, htmlMessage);
    }

    private async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        try
        {
            var webhookUrl = _configuration["Email:WebhookUrl"] ?? "https://n8n.tail180835.ts.net/webhook/msft/outlook/send";
            
            var httpClient = _httpClientFactory.CreateClient();
            
            var payload = new
            {
                to = email,
                subject = subject,
                body = htmlMessage
            };

            var jsonContent = JsonSerializer.Serialize(payload);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            _logger.LogInformation("Sending email to {Email} with subject '{Subject}'", email, subject);

            var response = await httpClient.PostAsync(webhookUrl, content);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Email sent successfully to {Email}", email);
            }
            else
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                _logger.LogError("Failed to send email to {Email}. Status: {StatusCode}, Response: {Response}", 
                    email, response.StatusCode, responseBody);
                throw new Exception($"Failed to send email. Status: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email to {Email}", email);
            throw;
        }
    }
}