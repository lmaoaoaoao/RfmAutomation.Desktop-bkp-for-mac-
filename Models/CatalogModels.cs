using System.Text.Json.Serialization;

namespace RfmAutomation.Desktop.Models;

public sealed class CatalogInfo
{
    [JsonPropertyName("date")]
    public DateTime? Date { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("idXml")]
    public string? IdXml { get; set; }
}