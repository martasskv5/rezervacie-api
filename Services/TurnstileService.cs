using System.Text.Json.Serialization;

public class TurnstileService
{
    private readonly HttpClient _httpClient;
    private readonly string _secretKey;
    private readonly ILogger<TurnstileService> _logger;
    
    public TurnstileService(IConfiguration config, HttpClient httpClient, ILogger<TurnstileService> logger)
    {
        _secretKey = config["Turnstile:SecretKey"]!;
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> VerifyAsync(string token, string? remoteIp = null)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        if (string.IsNullOrWhiteSpace(_secretKey))
        {
            _logger.LogError("Turnstile secret key is not configured");
            return false;
        }

        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["secret"] = _secretKey,
            ["response"] = token,
            ["remoteip"] = remoteIp ?? string.Empty
        });

        try
        {
            var response = await _httpClient.PostAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                content);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.LogWarning(
                    "Turnstile verification failed with status {StatusCode}. Response: {ResponseBody}",
                    response.StatusCode,
                    errorBody);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<TurnstileResponse>();
            if (result?.Success == true)
            {
                return true;
            }

            _logger.LogWarning(
                "Turnstile verification rejected token. Errors: {ErrorCodes}",
                result?.ErrorCodes is { Count: > 0 } ? string.Join(", ", result.ErrorCodes) : "none");
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Turnstile verification request failed");
            return false;
        }
    }
}

public class TurnstileResponse
{
    public bool Success { get; set; }
    [JsonPropertyName("error-codes")]
    public List<string>? ErrorCodes { get; set; }
    public string? ChallengeTs { get; set; }
    public string? Hostname { get; set; }
    public string? Action { get; set; }
    public string? CData { get; set; }
}