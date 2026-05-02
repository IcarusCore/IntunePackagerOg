using System.Buffers;
using System.Text;
using Microsoft.Extensions.Logging;
using PeNet;

namespace IntunePackager.Core.Analysis;

/// <summary>
/// Detects the type of installer from file analysis.
/// </summary>
public class InstallerDetector
{
    private readonly ILogger<InstallerDetector> _logger;

    private static readonly byte[] MsiMagic = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };
    private static readonly byte[] PeMagic = { 0x4D, 0x5A };
    private static readonly byte[] ZipMagic = { 0x50, 0x4B, 0x03, 0x04 };

    private static readonly string[] InnoSetupSignatures =
    {
        "Inno Setup",
        "JRSoftware.Inno",
        "InnoSetupVersion",
        "Inno Setup Setup Data",
    };

    private static readonly string[] NsisSignatures =
    {
        "Nullsoft.NSIS",
        "NSIS Error",
        "NullsoftInst",
        "Nullsoft Install System",
    };

    private static readonly string[] InstallShieldSignatures =
    {
        "InstallShield",
        "InstallShield Software Corporation",
        "Setup.exe InstallShield",
    };

    private static readonly string[] WixBurnSignatures =
    {
        ".wixburn",
        "WixBundleManifest",
        "WixBundle",
    };

    public InstallerDetector(ILogger<InstallerDetector> logger)
    {
        _logger = logger;
    }

    public (InstallerType Type, int Confidence) DetectInstallerType(string filePath)
    {
        if (!File.Exists(filePath))
        {
            _logger.LogError("File not found: {FilePath}", filePath);
            return (InstallerType.Unknown, 0);
        }

        var extension = Path.GetExtension(filePath).ToLowerInvariant();

        try
        {
            byte[] header = new byte[8192];
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                ReadFully(fs, header);
            }

            switch (extension)
            {
                case ".msi":
                    if (StartsWithMagic(header, MsiMagic))
                        return (InstallerType.Msi, 100);
                    break;
                case ".msp":
                    if (StartsWithMagic(header, MsiMagic))
                        return (InstallerType.Msp, 100);
                    break;
                case ".msix":
                case ".appx":
                    if (StartsWithMagic(header, ZipMagic))
                        return (InstallerType.Msix, 100);
                    break;
                case ".exe":
                    return DetectExeInstallerType(filePath);
            }

            if (StartsWithMagic(header, MsiMagic))
                return (InstallerType.Msi, 90);

            if (StartsWithMagic(header, PeMagic))
                return DetectExeInstallerType(filePath);

            if (StartsWithMagic(header, ZipMagic))
            {
                if (extension is ".msix" or ".appx")
                    return (InstallerType.Msix, 95);
                return (InstallerType.SelfExtractingArchive, 60);
            }

            return (InstallerType.Unknown, 0);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting installer type for {FilePath}", filePath);
            return (InstallerType.Unknown, 0);
        }
    }

    private (InstallerType Type, int Confidence) DetectExeInstallerType(string filePath)
    {
        try
        {
            var fileContent = ReadFileStrings(filePath);

            if (ContainsAnySignature(fileContent, InnoSetupSignatures))
                return (InstallerType.InnoSetup, 95);

            if (ContainsAnySignature(fileContent, NsisSignatures))
                return (InstallerType.Nsis, 95);

            if (ContainsAnySignature(fileContent, InstallShieldSignatures))
                return (InstallerType.InstallShield, 90);

            if (ContainsAnySignature(fileContent, WixBurnSignatures))
                return (InstallerType.WixBurn, 90);

            try
            {
                _ = new PeFile(filePath);

                var fileVersionInfo = System.Diagnostics.FileVersionInfo.GetVersionInfo(filePath);
                var stringsToCheck = new[]
                {
                    fileVersionInfo.ProductName ?? string.Empty,
                    fileVersionInfo.CompanyName ?? string.Empty,
                    fileVersionInfo.FileDescription ?? string.Empty,
                    fileVersionInfo.Comments ?? string.Empty,
                    fileVersionInfo.LegalCopyright ?? string.Empty,
                };

                foreach (var value in stringsToCheck)
                {
                    if (ContainsAnySignature(value, InnoSetupSignatures))
                        return (InstallerType.InnoSetup, 90);
                    if (ContainsAnySignature(value, NsisSignatures))
                        return (InstallerType.Nsis, 90);
                    if (ContainsAnySignature(value, InstallShieldSignatures))
                        return (InstallerType.InstallShield, 85);
                }

                return (InstallerType.GenericExe, 50);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "PE analysis failed, falling back to GenericExe");
            }

            return (InstallerType.GenericExe, 30);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in EXE installer type detection");
            return (InstallerType.GenericExe, 20);
        }
    }

    private static string ReadFileStrings(string filePath)
    {
        const int maxReadSize = 1024 * 1024;
        var sb = new StringBuilder();

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var length = (int)Math.Min(maxReadSize, fs.Length);
            var buffer = ArrayPool<byte>.Shared.Rent(length);

            try
            {
                var read = 0;
                while (read < length)
                {
                    var n = fs.Read(buffer, read, length - read);
                    if (n == 0) break;
                    read += n;
                }

                var current = new StringBuilder();
                for (int i = 0; i < read; i++)
                {
                    var b = buffer[i];
                    if (b >= 32 && b < 127)
                    {
                        current.Append((char)b);
                    }
                    else
                    {
                        if (current.Length >= 4)
                        {
                            sb.Append(current);
                            sb.Append('\n');
                        }
                        current.Clear();
                    }
                }
                if (current.Length >= 4)
                {
                    sb.Append(current);
                    sb.Append('\n');
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
        catch
        {
            // Best-effort string scan.
        }

        return sb.ToString();
    }

    private static void ReadFully(Stream stream, byte[] buffer)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var n = stream.Read(buffer, read, buffer.Length - read);
            if (n == 0) break;
            read += n;
        }
    }

    private static bool StartsWithMagic(byte[] data, byte[] magic)
    {
        if (data.Length < magic.Length) return false;
        for (int i = 0; i < magic.Length; i++)
        {
            if (data[i] != magic[i]) return false;
        }
        return true;
    }

    private static bool ContainsAnySignature(string content, string[] signatures) =>
        signatures.Any(sig => content.Contains(sig, StringComparison.OrdinalIgnoreCase));

    public static string GetSuggestedSilentArgs(InstallerType type) => type switch
    {
        InstallerType.Msi => "/qn /norestart",
        InstallerType.InnoSetup => "/VERYSILENT /NORESTART /SP-",
        InstallerType.Nsis => "/S",
        InstallerType.InstallShield => "/s /v\"/qn /norestart\"",
        InstallerType.WixBurn => "/quiet /norestart",
        InstallerType.GenericExe => "/S /silent /quiet",
        _ => string.Empty,
    };

    public static string GetSuggestedUninstallArgs(InstallerType type) => type switch
    {
        InstallerType.Msi => "/qn /norestart",
        InstallerType.InnoSetup => "/VERYSILENT /NORESTART",
        InstallerType.Nsis => "/S",
        InstallerType.InstallShield => "/s",
        InstallerType.WixBurn => "/quiet /norestart /uninstall",
        _ => "/S /silent /quiet",
    };
}
