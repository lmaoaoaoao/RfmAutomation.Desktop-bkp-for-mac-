using System.IO;
using System.Text;
using System.Text.Json;
using RfmAutomation.Desktop.Models;

namespace RfmAutomation.Desktop.Services;

public sealed class EnvelopeLogger
{
    private readonly RfmOptions _options;

    public EnvelopeLogger(RfmOptions options)
    {
        _options = options;
    }

    public async Task SaveAsync(
        string operation,
        string url,
        object? request,
        object? response,
        int? httpStatusCode,
        CancellationToken cancellationToken = default)
    {
        var basePath = Path.Combine(_options.Storage.BasePath, "Envelopes");
        Directory.CreateDirectory(basePath);

        var safeOperation = string.Join("_", operation.Split(Path.GetInvalidFileNameChars()));
        var fileName = $"{DateTime.Now:yyyyMMdd_HHmmss_fff}_{_options.ActiveContour}_{safeOperation}.json";
        var path = Path.Combine(basePath, fileName);

        var envelope = new
        {
            dateTime = DateTimeOffset.Now,
            contour = _options.ActiveContour,
            operation,
            url,
            httpStatusCode,
            request,
            response
        };

        var json = JsonSerializer.Serialize(envelope, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        await File.WriteAllTextAsync(path, json, Encoding.UTF8, cancellationToken);
    }
}