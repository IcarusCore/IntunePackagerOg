using System.Net.Http;
using Microsoft.Extensions.Logging;
using IntunePackager.Core.Security;

namespace IntunePackager.Core.Tools;

public class ToolDownloadResult
{
    public bool Success { get; set; }
    public string? Path { get; set; }
    public string? Error { get; set; }
    public string? Sha256 { get; set; }
}

/// <summary>
/// Downloads IntuneWinAppUtil.exe directly from Microsoft's GitHub repository.
/// </summary>
public class ToolDownloader
{
    public const string DownloadUrl =
        "https://raw.githubusercontent.com/microsoft/Microsoft-Win32-Content-Prep-Tool/master/IntuneWinAppUtil.exe";

    private readonly HttpClient _http;
    private readonly FileHasher _hasher;
    private readonly SignatureValidator _signatureValidator;
    private readonly ILogger<ToolDownloader> _logger;

    public ToolDownloader(
        HttpClient http,
        FileHasher hasher,
        SignatureValidator signatureValidator,
        ILogger<ToolDownloader> logger)
    {
        _http = http;
        _hasher = hasher;
        _signatureValidator = signatureValidator;
        _logger = logger;
    }

    /// <summary>
    /// Download IntuneWinAppUtil to the given destination path. Verifies that
    /// the resulting file is a valid Authenticode-signed Microsoft executable.
    /// </summary>
    public async Task<ToolDownloadResult> DownloadAsync(
        string destinationPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            using var response = await _http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken);

            var tempPath = destinationPath + ".tmp";
            await using (var destStream = File.Create(tempPath))
            {
                var buffer = new byte[81920];
                long received = 0;
                int bytesRead;
                while ((bytesRead = await sourceStream.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    await destStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                    received += bytesRead;
                    if (totalBytes > 0)
                        progress?.Report((double)received / totalBytes);
                }
            }

            // Verify the downloaded file is a valid signed Microsoft exe.
            var signature = _signatureValidator.Validate(tempPath, checkRevocationOnline: false);
            if (!signature.IsSigned)
            {
                File.Delete(tempPath);
                return new ToolDownloadResult { Success = false, Error = "Downloaded file is not Authenticode-signed; refusing to use it." };
            }
            if (!IsMicrosoftSubject(signature.Subject))
            {
                File.Delete(tempPath);
                return new ToolDownloadResult
                {
                    Success = false,
                    Error = $"Downloaded file is not signed by Microsoft (signer: {signature.Subject ?? "unknown"})",
                };
            }

            if (File.Exists(destinationPath))
                File.Delete(destinationPath);
            File.Move(tempPath, destinationPath);

            var sha = await _hasher.ComputeHashAsync(destinationPath, cancellationToken);
            _logger.LogInformation("Downloaded IntuneWinAppUtil to {Path} (SHA256 {Sha})", destinationPath, sha);

            return new ToolDownloadResult { Success = true, Path = destinationPath, Sha256 = sha };
        }
        catch (OperationCanceledException)
        {
            return new ToolDownloadResult { Success = false, Error = "Download cancelled" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to download IntuneWinAppUtil");
            return new ToolDownloadResult { Success = false, Error = ex.Message };
        }
    }

    public static string DefaultInstallPath
    {
        get
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IntunePackager", "Tools");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "IntuneWinAppUtil.exe");
        }
    }

    private static bool IsMicrosoftSubject(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject)) return false;
        return subject.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
    }
}
