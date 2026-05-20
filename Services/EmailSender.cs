using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Rezervacie.Api.Models;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Rezervacie.Api.Services;

public class EmailSender : IEmailSender<ApplicationUser>
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<EmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _environment = environment;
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

        var htmlMessage = await LoadTemplateAsync(
            "ConfirmationEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["ConfirmationLink"] = customLink
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
    {
        var subject = "Obnovenie hesla";
        var htmlMessage = await LoadTemplateAsync(
            "PasswordResetLinkEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["ResetLink"] = resetLink
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode)
    {
        var resetBaseUrl = _configuration["Email:PasswordResetUrl"] ?? "http://localhost:4200/auth/reset-password";

        var resetLink = $"{resetBaseUrl}?email={Uri.EscapeDataString(email)}&code={Uri.EscapeDataString(resetCode)}";

        var subject = "Kód na obnovenie hesla";
        var htmlMessage = await LoadTemplateAsync(
            "PasswordResetCodeEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["ResetLink"] = resetLink,
                ["ResetCode"] = resetCode
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendSuccessfulReservationEmailAsync(string email, string propertyName, DateTime checkIn, DateTime checkOut)
    {
        await SendReservationCreatedGuestEmailAsync(email, propertyName, checkIn, checkOut, string.Empty);
    }

    public async Task SendReservationCreatedGuestEmailAsync(
        string email,
        string propertyName,
        DateTime checkIn,
        DateTime checkOut,
        string cancellationLink)
    {
        var subject = "Úspešná rezervácia";
        var htmlMessage = await LoadTemplateAsync(
            "SuccessfulReservationEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["PropertyName"] = propertyName,
                ["CheckIn"] = checkIn.ToString("yyyy-MM-dd"),
                ["CheckOut"] = checkOut.ToString("yyyy-MM-dd"),
                ["CancellationLink"] = cancellationLink
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendReservationCreatedOwnerEmailAsync(
        string ownerEmail,
        string propertyName,
        string guestName,
        string guestEmail,
        DateTime checkIn,
        DateTime checkOut,
        int spacesUsed,
        decimal totalPrice)
    {
        var subject = "Nová rezervácia na nehnuteľnosti";
        var htmlMessage = await LoadTemplateAsync(
            "OwnerReservationCreatedEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = ownerEmail,
                ["PropertyName"] = propertyName,
                ["GuestName"] = guestName,
                ["GuestEmail"] = guestEmail,
                ["CheckIn"] = checkIn.ToString("yyyy-MM-dd"),
                ["CheckOut"] = checkOut.ToString("yyyy-MM-dd"),
                ["SpacesUsed"] = spacesUsed.ToString(),
                ["TotalPrice"] = totalPrice.ToString("0.00")
            });

        await SendEmailAsync(ownerEmail, subject, htmlMessage);
    }

    public async Task SendReservationStatusChangedEmailAsync(
        string email,
        string propertyName,
        DateTime checkIn,
        DateTime checkOut,
        string status)
    {
        var subject = "Aktualizacia stavu rezervacie";
        var htmlMessage = await LoadTemplateAsync(
            "ReservationStatusChangedEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["PropertyName"] = propertyName,
                ["CheckIn"] = checkIn.ToString("yyyy-MM-dd"),
                ["CheckOut"] = checkOut.ToString("yyyy-MM-dd"),
                ["Status"] = status
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendReservationDeletedEmailAsync(
        string email,
        string propertyName,
        DateTime checkIn,
        DateTime checkOut,
        string message)
    {
        var subject = "Rezervacia bola zrusena";
        var htmlMessage = await LoadTemplateAsync(
            "ReservationDeletedEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["PropertyName"] = propertyName,
                ["CheckIn"] = checkIn.ToString("yyyy-MM-dd"),
                ["CheckOut"] = checkOut.ToString("yyyy-MM-dd"),
                ["Message"] = message
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    public async Task SendUserDeletedEmailAsync(string email)
    {
        var subject = "Účet bol zrušený";
        var htmlMessage = await LoadTemplateAsync(
            "DeleteUserEmail.html",
            new Dictionary<string, string>
            {
                ["Email"] = email
            });

        await SendEmailAsync(email, subject, htmlMessage);
    }

    private async Task<string> LoadTemplateAsync(string templateFileName, IReadOnlyDictionary<string, string> values)
    {
        var templatePath = Path.Combine(_environment.ContentRootPath, "EmailTemplates", templateFileName);

        if (!File.Exists(templatePath))
        {
            throw new FileNotFoundException($"Email template not found: {templateFileName}", templatePath);
        }

        var template = await File.ReadAllTextAsync(templatePath);

        foreach (var value in values)
        {
            template = template.Replace($"{{{{{value.Key}}}}}", WebUtility.HtmlEncode(value.Value));
        }

        return template;
    }

    private async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var webhookUrl = _configuration["Email:WebhookUrl"] ?? "https://n8n.tail180835.ts.net/webhook/msft/outlook/send";
        var timeoutSeconds = _configuration.GetValue<int?>("Email:TimeoutSeconds") ?? 15;
        var retryCount = Math.Max(1, _configuration.GetValue<int?>("Email:RetryCount") ?? 3);
        var retryDelayMs = Math.Max(0, _configuration.GetValue<int?>("Email:RetryDelayMs") ?? 500);

        var httpClient = _httpClientFactory.CreateClient();

        var payload = new
        {
            sender_email = "admin@0z6sw.qzz.io",
            recipient_emails = email,
            subject = subject,
            body = htmlMessage,
            user = "admin@0z6sw.onmicrosoft.com"
        };

        var jsonContent = JsonSerializer.Serialize(payload);

        _logger.LogInformation(
            "Sending email to {Email} with subject '{Subject}' via {WebhookUrl}",
            email,
            subject,
            webhookUrl);

        Exception? lastException = null;

        for (var attempt = 1; attempt <= retryCount; attempt++)
        {
            try
            {
                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
                using var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                var response = await httpClient.PostAsync(webhookUrl, content, timeoutCts.Token);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Email sent successfully to {Email}", email);
                    return;
                }

                var responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);
                var statusCode = (int)response.StatusCode;

                if (statusCode >= 500 && attempt < retryCount)
                {
                    _logger.LogWarning(
                        "Email send failed for {Email} with HTTP {StatusCode} on attempt {Attempt}/{RetryCount}. Retrying. Response: {Response}",
                        email,
                        statusCode,
                        attempt,
                        retryCount,
                        responseBody);

                    await Task.Delay(retryDelayMs * attempt);
                    continue;
                }

                throw new HttpRequestException(
                    $"Email webhook returned HTTP {(int)response.StatusCode} ({response.StatusCode}). Body: {responseBody}");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                lastException = ex;

                if (attempt == retryCount)
                {
                    break;
                }

                _logger.LogWarning(
                    ex,
                    "Transient email send failure for {Email} on attempt {Attempt}/{RetryCount}. Retrying in {DelayMs}ms",
                    email,
                    attempt,
                    retryCount,
                    retryDelayMs * attempt);

                await Task.Delay(retryDelayMs * attempt);
            }
        }

        _logger.LogError(
            lastException,
            "Error sending email to {Email} via {WebhookUrl} after {RetryCount} attempts",
            email,
            webhookUrl,
            retryCount);

        throw new InvalidOperationException(
            $"Failed to send email to '{email}' via '{webhookUrl}' after {retryCount} attempts.",
            lastException);
    }
}