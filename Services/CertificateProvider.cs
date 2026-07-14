using System.Security.Cryptography.X509Certificates;
using RfmAutomation.Desktop.Models;

namespace RfmAutomation.Desktop.Services;

public sealed class CertificateProvider
{
    public X509Certificate2? SelectCertificate()
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);

        var selected = X509Certificate2UI.SelectFromCollection(
            store.Certificates,
            "Выбор сертификата",
            "Выберите сертификат для подключения к Росфинмониторингу",
            X509SelectionFlag.SingleSelection);

        return selected.Count > 0 ? selected[0] : null;
    }

    public X509Certificate2 GetCertificate(ContourOptions options)
    {
        var storeLocation = options.CertificateStoreLocation.Equals("LocalMachine", StringComparison.OrdinalIgnoreCase)
            ? StoreLocation.LocalMachine
            : StoreLocation.CurrentUser;

        using var store = new X509Store(StoreName.My, storeLocation);
        store.Open(OpenFlags.ReadOnly);

        var thumbprint = NormalizeThumbprint(options.CertificateThumbprint);

        var certs = store.Certificates.Find(
            X509FindType.FindByThumbprint,
            thumbprint,
            validOnly: false);

        if (certs.Count == 0)
            throw new InvalidOperationException($"Сертификат не найден. Thumbprint: {thumbprint}");

        var cert = certs[0];

        if (!cert.HasPrivateKey)
            throw new InvalidOperationException("Сертификат найден, но закрытый ключ недоступен.");

        return cert;
    }

    private static string NormalizeThumbprint(string value)
    {
        return value
            .Replace(" ", "")
            .Replace(":", "")
            .Replace("\u200e", "")
            .Replace("\u200f", "")
            .Trim()
            .ToUpperInvariant();
    }
}