using System.Text.Json.Serialization;

public class TurnstileService
{
    private readonly HttpClient _httpClient;
    private readonly string _secretKey;
    
    public TurnstileService(IConfiguration config, HttpClient httpClient)
    {
        _secretKey = config["Turnstile:SecretKey"]!;
        _httpClient = httpClient;
    }

    public async Task<bool> VerifyAsync(string token, string? remoteIp = null)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["secret"] = _secretKey,
            ["response"] = token,
            ["remoteip"] = remoteIp ?? string.Empty
        });

        var response = await _httpClient.PostAsync(
            "https://challenges.cloudflare.com/turnstile/v0/siteverify", 
            content);
        
        response.EnsureSuccessStatusCode();
        
        var result = await response.Content.ReadFromJsonAsync<TurnstileResponse>();
        return result?.Success == true;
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