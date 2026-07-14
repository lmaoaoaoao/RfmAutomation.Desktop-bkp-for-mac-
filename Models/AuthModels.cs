using System.Text.Json.Serialization;

namespace RfmAutomation.Desktop.Models;

public sealed class AuthRequest
{
    [JsonPropertyName("userName")]
    public string UserName { get; set; } = "";

    [JsonPropertyName("password")]
    public string Password { get; set; } = "";
}

public sealed class AuthResponse
{
    [JsonPropertyName("value")]
    public AuthValue? Value { get; set; }

    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("error")]
    public object? Error { get; set; }

    [JsonPropertyName("hasErrors")]
    public bool HasErrors { get; set; }
}

public sealed class AuthValue
{
    [JsonPropertyName("accessToken")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("refreshToken")]
    public string? RefreshToken { get; set; }

    [JsonPropertyName("currentUser")]
    public object? CurrentUser { get; set; }
}