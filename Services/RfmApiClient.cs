using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using RfmAutomation.Desktop.Models;

namespace RfmAutomation.Desktop.Services;

public sealed class RfmApiClient
{
    private readonly RfmOptions _options;
    private readonly CertificateProvider _certificateProvider;
    private readonly EnvelopeLogger _envelopeLogger;

    private HttpClient? _httpClient;
    private string? _accessToken;

    public RfmApiClient(
        RfmOptions options,
        CertificateProvider certificateProvider,
        EnvelopeLogger envelopeLogger)
    {
        _options = options;
        _certificateProvider = certificateProvider;
        _envelopeLogger = envelopeLogger;
    }

    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(_accessToken);

    public void Reset()
    {
        _httpClient?.Dispose();
        _httpClient = null;
        _accessToken = null;
    }

    private HttpClient GetClient()
    {
        if (_httpClient != null)
            return _httpClient;

        var contour = _options.GetActiveContour();
        var cert = _certificateProvider.GetCertificate(contour);

        var handler = new HttpClientHandler
        {
            ClientCertificateOptions = ClientCertificateOption.Manual
        };

        handler.ClientCertificates.Add(cert);

        _httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(NormalizeBaseUrl(contour.BaseUrl)),
            Timeout = TimeSpan.FromSeconds(120)
        };

        return _httpClient;
    }

    public async Task<string> AuthenticateAsync(CancellationToken cancellationToken = default)
    {
        var contour = _options.GetActiveContour();

        var request = new AuthRequest
        {
            UserName = contour.UserName,
            Password = contour.Password
        };

        var client = GetClient();
        var response = await client.PostAsJsonAsync("authenticate", request, cancellationToken);
        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: cancellationToken);

        await _envelopeLogger.SaveAsync(
            "authenticate",
            "authenticate",
            new { userName = request.UserName, password = "***" },
            authResponse,
            (int)response.StatusCode,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var token = authResponse?.Value?.AccessToken;

        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("accessToken отсутствует в ответе авторизации.");

        _accessToken = token;

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("bearer", token);

        return token;
    }

    private async Task EnsureAuthAsync()
    {
        if (!IsAuthenticated)
            await AuthenticateAsync();
    }

    public async Task<CatalogInfo?> GetCatalogInfoAsync(string url, string operation)
    {
        await EnsureAuthAsync();

        var client = GetClient();
        var response = await client.PostAsync(url, null);
        var result = await response.Content.ReadFromJsonAsync<CatalogInfo>();

        await _envelopeLogger.SaveAsync(operation, url, null, result, (int)response.StatusCode);

        response.EnsureSuccessStatusCode();

        return result;
    }

    public async Task<string> DownloadCatalogFileAsync(
        string url,
        string idXml,
        string fileNamePrefix,
        bool isUnCatalog = false)
    {
        await EnsureAuthAsync();

        var client = GetClient();

        var form = isUnCatalog
            ? new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = idXml,
                ["to_encode"] = "false"
            })
            : new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = idXml
            });

        var response = await client.PostAsync(url, form);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        await _envelopeLogger.SaveAsync(
            $"download_{fileNamePrefix}",
            url,
            new { id = idXml },
            new { bytes = bytes.Length },
            (int)response.StatusCode);

        response.EnsureSuccessStatusCode();

        var dir = Path.Combine(_options.Storage.BasePath, "Catalogs", fileNamePrefix, DateTime.Now.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(dir);

        var extension = isUnCatalog ? "xml" : "zip";
        var path = Path.Combine(dir, $"{fileNamePrefix}_{idXml}.{extension}");

        await File.WriteAllBytesAsync(path, bytes);

        return path;
    }

    public async Task<FormalizedMessageResponse?> SendFormalizedMessageAsync(
        string filePath,
        string signPath)
    {
        await EnsureAuthAsync();

        var client = GetClient();

        await using var fileStream = File.OpenRead(filePath);
        await using var signStream = File.OpenRead(signPath);

        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(fileStream), "file", Path.GetFileName(filePath));
        content.Add(new StreamContent(signStream), "sign", Path.GetFileName(signPath));

        var response = await client.PostAsync("formalized-message/send", content);
        var result = await response.Content.ReadFromJsonAsync<FormalizedMessageResponse>();

        await _envelopeLogger.SaveAsync(
            "formalized_message_send",
            "formalized-message/send",
            new
            {
                file = Path.GetFileName(filePath),
                sign = Path.GetFileName(signPath)
            },
            result,
            (int)response.StatusCode);

        response.EnsureSuccessStatusCode();

        return result;
    }

    public async Task<FormalizedMessageResponse?> SendFormalizedMessageWithMchdAsync(
        string filePath,
        string signPath,
        IReadOnlyList<string> mchdFiles,
        IReadOnlyList<string> mchdSignFiles)
    {
        await EnsureAuthAsync();

        var client = GetClient();

        using var content = new MultipartFormDataContent();

        await using var fileStream = File.OpenRead(filePath);
        await using var signStream = File.OpenRead(signPath);

        content.Add(new StreamContent(fileStream), "file", Path.GetFileName(filePath));
        content.Add(new StreamContent(signStream), "sign", Path.GetFileName(signPath));

        var openedStreams = new List<FileStream>();

        try
        {
            foreach (var mchd in mchdFiles)
            {
                var stream = File.OpenRead(mchd);
                openedStreams.Add(stream);
                content.Add(new StreamContent(stream), "mchd", Path.GetFileName(mchd));
            }

            foreach (var mchdSign in mchdSignFiles)
            {
                var stream = File.OpenRead(mchdSign);
                openedStreams.Add(stream);
                content.Add(new StreamContent(stream), "mchdSign", Path.GetFileName(mchdSign));
            }

            var response = await client.PostAsync("formalized-message/send-with-mchd", content);
            var result = await response.Content.ReadFromJsonAsync<FormalizedMessageResponse>();

            await _envelopeLogger.SaveAsync(
                "formalized_message_send_with_mchd",
                "formalized-message/send-with-mchd",
                new
                {
                    file = Path.GetFileName(filePath),
                    sign = Path.GetFileName(signPath),
                    mchd = mchdFiles.Select(Path.GetFileName),
                    mchdSign = mchdSignFiles.Select(Path.GetFileName)
                },
                result,
                (int)response.StatusCode);

            response.EnsureSuccessStatusCode();

            return result;
        }
        finally
        {
            foreach (var stream in openedStreams)
                await stream.DisposeAsync();
        }
    }

    public async Task<FormalizedMessageResponse?> CheckFormalizedMessageStatusAsync(
        string idFormalizedMessage,
        string? idExternal)
    {
        await EnsureAuthAsync();

        var client = GetClient();

        var request = new FormalizedMessageStatusRequest
        {
            IdFormalizedMessage = idFormalizedMessage,
            IdExternal = idExternal
        };

        var response = await client.PostAsJsonAsync("formalized-message/check-status", request);
        var result = await response.Content.ReadFromJsonAsync<FormalizedMessageResponse>();

        await _envelopeLogger.SaveAsync(
            "formalized_message_check_status",
            "formalized-message/check-status",
            request,
            result,
            (int)response.StatusCode);

        response.EnsureSuccessStatusCode();

        return result;
    }

    public async Task<string> GetFormalizedMessageTicketAsync(
        string idFormalizedMessage,
        string? idExternal)
    {
        await EnsureAuthAsync();

        var client = GetClient();

        var request = new FormalizedMessageStatusRequest
        {
            IdFormalizedMessage = idFormalizedMessage,
            IdExternal = idExternal
        };

        var response = await client.PostAsJsonAsync("formalized-message/get-ticket", request);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        await _envelopeLogger.SaveAsync(
            "formalized_message_get_ticket",
            "formalized-message/get-ticket",
            request,
            new { bytes = bytes.Length },
            (int)response.StatusCode);

        response.EnsureSuccessStatusCode();

        var dir = Path.Combine(_options.Storage.BasePath, "Tickets", DateTime.Now.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(dir);

        var path = Path.Combine(dir, $"{idFormalizedMessage}_ticket.bin");
        await File.WriteAllBytesAsync(path, bytes);

        return path;
    }

    private static string NormalizeBaseUrl(string url)
    {
        return url.EndsWith("/") ? url : url + "/";
    }
}