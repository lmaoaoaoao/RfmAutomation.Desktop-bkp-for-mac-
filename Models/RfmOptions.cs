namespace RfmAutomation.Desktop.Models;

public sealed class RfmOptions
{
    public string ActiveContour { get; set; } = "Test";
    public StorageOptions Storage { get; set; } = new();
    public Dictionary<string, ContourOptions> Contours { get; set; } = new();

    public ContourOptions GetActiveContour()
    {
        if (!Contours.TryGetValue(ActiveContour, out var contour))
            throw new InvalidOperationException($"Контур '{ActiveContour}' не найден.");

        return contour;
    }
}

public sealed class StorageOptions
{
    public string BasePath { get; set; } = @"D:\RFM";
}

public sealed class ContourOptions
{
    public string DisplayName { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string CertificateThumbprint { get; set; } = "";
    public string CertificateStoreLocation { get; set; } = "CurrentUser";
}