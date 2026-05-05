using System.Net.Http;
using System.Net.Sockets;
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

    private const int MaxAttempts = 3;
    private static readonly TimeSpan[] BackoffDelays =
    {
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(4),
    };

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
    /// Retries up to 3 times on transient network/IO errors with exponential backoff.
    /// </summary>
    public async Task<ToolDownloadResult> DownloadAsync(
        string destinationPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Exception? lastTransient = null;

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await DownloadOnceAsync(destinationPath, progress, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new ToolDownloadResult { Success = false, Error = "Download cancelled" };
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                lastTransient = ex;
                _logger.LogWarning(
                    "Download attempt {Attempt}/{Max} failed (transient): {Message}",
                    attempt, MaxAttempts, ex.Message);

                if (attempt < MaxAttempts)
                {
                    try
                    {
                        await Task.Delay(BackoffDelays[attempt - 1], cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        return new ToolDownloadResult { Success = false, Error = "Download cancelled" };
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to download IntuneWinAppUtil (non-transient)");
                return new ToolDownloadResult { Success = false, Error = ex.Message };
            }
        }

        var msg = lastTransient is null
            ? $"Download failed after {MaxAttempts} attempts."
            : $"Download failed after {MaxAttempts} attempts. Last error: {lastTransient.Message}";
        _logger.LogError(lastTransient, "All download attempts failed");
        return new ToolDownloadResult { Success = false, Error = msg };
    }

    private async Task<ToolDownloadResult> DownloadOnceAsync(
        string destinationPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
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
        // Signature failures are NOT transient — bubble up as a permanent failure.
        var signature = _signatureValidator.Validate(tempPath, checkRevocationOnline: false);
        if (!signature.IsSigned)
        {
            TryDelete(tempPath);
            return new ToolDownloadResult { Success = false, Error = "Downloaded file is not Authenticode-signed; refusing to use it." };
        }
        if (!IsMicrosoftSubject(signature.Subject))
        {
            TryDelete(tempPath);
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

    private static bool IsTransient(Exception ex)
    {
        // Non-cancellation TaskCanceledException is HttpClient's timeout signal.
        if (ex is TaskCanceledException) return true;
        if (ex is IOException) return true;
        if (ex is SocketException) return true;
        if (ex is HttpRequestException hre)
        {
            // 4xx is a client error and won't fix itself. Only retry network-level
            // failures (no status code) and 408/429/5xx.
            if (hre.StatusCode is { } code)
            {
                var n = (int)code;
                return n == 408 || n == 429 || n >= 500;
            }
            return true;
        }
        return false;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { /* best effort */ }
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
