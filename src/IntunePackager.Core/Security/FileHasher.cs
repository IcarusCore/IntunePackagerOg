using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace IntunePackager.Core.Security;

/// <summary>
/// Computes cryptographic hashes of files using FIPS-compliant algorithms.
/// </summary>
public class FileHasher
{
    private readonly ILogger<FileHasher> _logger;
    private const int BufferSize = 1024 * 1024; // 1 MB buffer for large files

    public FileHasher(ILogger<FileHasher> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Compute SHA256 hash of a file asynchronously
    /// </summary>
    public async Task<string> ComputeHashAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        try
        {
            _logger.LogDebug("Computing SHA256 hash for: {FilePath}", filePath);

            // Use FIPS-compliant SHA256
            using var sha256 = SHA256.Create();
            await using var stream = new FileStream(
                filePath, 
                FileMode.Open, 
                FileAccess.Read, 
                FileShare.Read, 
                BufferSize, 
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            var hash = await sha256.ComputeHashAsync(stream, cancellationToken);
            var hashString = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();

            _logger.LogDebug("Hash computed: {Hash}", hashString);
            return hashString;
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Hash computation cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error computing hash for: {FilePath}", filePath);
            throw;
        }
    }

    /// <summary>
    /// Compute SHA256 hash of a file synchronously (for smaller files)
    /// </summary>
    public string ComputeHash(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = sha256.ComputeHash(stream);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>
    /// Compute SHA256 hash of a byte array
    /// </summary>
    public string ComputeHash(byte[] data)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(data);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>
    /// Verify a file's hash matches an expected value
    /// </summary>
    public async Task<bool> VerifyHashAsync(string filePath, string expectedHash, CancellationToken cancellationToken = default)
    {
        var actualHash = await ComputeHashAsync(filePath, cancellationToken);
        var match = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
        
        if (!match)
        {
            _logger.LogWarning("Hash mismatch for {FilePath}. Expected: {Expected}, Actual: {Actual}",
                filePath, expectedHash, actualHash);
        }

        return match;
    }

    /// <summary>
    /// Compute MD5 hash (for compatibility with some systems, not for security)
    /// </summary>
    public string ComputeMd5Hash(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        #pragma warning disable CA5351 // MD5 is used for compatibility, not security
        using var md5 = MD5.Create();
        using var stream = File.OpenRead(filePath);
        var hash = md5.ComputeHash(stream);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        #pragma warning restore CA5351
    }
}
