using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;

namespace IntunePackager.Core.Security;

public class SignatureValidationResult
{
    public bool IsSigned { get; set; }
    public bool IsValid { get; set; }
    public string? Subject { get; set; }
    public string? Issuer { get; set; }
    public DateTime? Timestamp { get; set; }
    public DateTime? NotBefore { get; set; }
    public DateTime? NotAfter { get; set; }
    public string? Thumbprint { get; set; }
    public string? ValidationError { get; set; }
    public List<string> CertificateChain { get; set; } = new();
}

/// <summary>
/// Validates Authenticode digital signatures on executables and MSI files.
/// </summary>
/// <remarks>
/// By default this runs entirely offline (no CRL/OCSP fetches). Pass
/// <c>checkRevocationOnline=true</c> to opt in to online revocation checks.
/// </remarks>
public class SignatureValidator
{
    private readonly ILogger<SignatureValidator> _logger;

    public SignatureValidator(ILogger<SignatureValidator> logger)
    {
        _logger = logger;
    }

    public Task<SignatureValidationResult> ValidateAsync(
        string filePath,
        bool checkRevocationOnline = false,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Validate(filePath, checkRevocationOnline), cancellationToken);

    public SignatureValidationResult Validate(string filePath, bool checkRevocationOnline = false)
    {
        var result = new SignatureValidationResult();

        if (!File.Exists(filePath))
        {
            result.ValidationError = "File not found";
            return result;
        }

        try
        {
            X509Certificate2? certificate;

            try
            {
                using var fileCert = X509Certificate.CreateFromSignedFile(filePath);
                certificate = new X509Certificate2(fileCert);
            }
            catch (CryptographicException)
            {
                result.IsSigned = false;
                return result;
            }

            using (certificate)
            {
                result.IsSigned = true;
                result.Thumbprint = certificate.Thumbprint;
                result.NotBefore = certificate.NotBefore;
                result.NotAfter = certificate.NotAfter;
                result.Subject = ExtractCommonName(certificate.Subject);
                result.Issuer = ExtractCommonName(certificate.Issuer);

                using var chain = new X509Chain();
                chain.ChainPolicy.RevocationMode = checkRevocationOnline
                    ? X509RevocationMode.Online
                    : X509RevocationMode.NoCheck;
                chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
                chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(15);

                var chainValid = chain.Build(certificate);

                foreach (var element in chain.ChainElements)
                    result.CertificateChain.Add(ExtractCommonName(element.Certificate.Subject));

                if (!chainValid)
                {
                    var errors = chain.ChainStatus
                        .Select(s => s.StatusInformation)
                        .Where(s => !string.IsNullOrWhiteSpace(s));

                    result.ValidationError = string.Join("; ", errors);
                    result.IsValid = false;
                }
                else
                {
                    result.IsValid = true;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating signature for: {FilePath}", filePath);
            result.ValidationError = ex.Message;
        }

        return result;
    }

    public bool IsSigned(string filePath)
    {
        try
        {
            using var cert = X509Certificate.CreateFromSignedFile(filePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ExtractCommonName(string distinguishedName)
    {
        var parts = distinguishedName.Split(',')
            .Select(p => p.Trim())
            .ToList();

        var cnPart = parts.FirstOrDefault(p => p.StartsWith("CN=", StringComparison.OrdinalIgnoreCase));

        if (cnPart != null)
            return cnPart.Substring(3).Trim('"');

        return parts.FirstOrDefault() ?? distinguishedName;
    }
}
