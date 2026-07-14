using System.Text.Json.Serialization;

namespace RfmAutomation.Desktop.Models;

public sealed class FormalizedMessageResponse
{
    [JsonPropertyName("IdFormalizedMessage")]
    public string? IdFormalizedMessage { get; set; }

    [JsonPropertyName("IdExternal")]
    public string? IdExternal { get; set; }

    [JsonPropertyName("IdFormalizedMessageStatus")]
    public int? IdFormalizedMessageStatus { get; set; }

    [JsonPropertyName("FormalizedMessageStatusName")]
    public string? FormalizedMessageStatusName { get; set; }

    [JsonPropertyName("Note")]
    public string? Note { get; set; }
}

public sealed class FormalizedMessageStatusRequest
{
    [JsonPropertyName("IdFormalizedMessage")]
    public string? IdFormalizedMessage { get; set; }

    [JsonPropertyName("IdExternal")]
    public string? IdExternal { get; set; }
}