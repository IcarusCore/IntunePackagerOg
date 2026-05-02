namespace IntunePackager.Core.Analysis;

/// <summary>
/// Types of installers that can be detected and analyzed
/// </summary>
public enum InstallerType
{
    /// <summary>
    /// Unknown installer type
    /// </summary>
    Unknown,

    /// <summary>
    /// Windows Installer (MSI)
    /// </summary>
    Msi,

    /// <summary>
    /// Windows Installer Patch (MSP)
    /// </summary>
    Msp,

    /// <summary>
    /// MSIX/AppX package
    /// </summary>
    Msix,

    /// <summary>
    /// Inno Setup installer
    /// </summary>
    InnoSetup,

    /// <summary>
    /// NSIS (Nullsoft Scriptable Install System)
    /// </summary>
    Nsis,

    /// <summary>
    /// InstallShield
    /// </summary>
    InstallShield,

    /// <summary>
    /// WiX Burn bootstrapper
    /// </summary>
    WixBurn,

    /// <summary>
    /// Self-extracting archive
    /// </summary>
    SelfExtractingArchive,

    /// <summary>
    /// Generic executable installer
    /// </summary>
    GenericExe
}

/// <summary>
/// Result of analyzing an installer file
/// </summary>
public class InstallerAnalysisResult
{
    /// <summary>
    /// Whether the analysis was successful
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Error message if analysis failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Detected installer type
    /// </summary>
    public InstallerType InstallerType { get; set; }

    /// <summary>
    /// Confidence score (0-100) for the detected type
    /// </summary>
    public int TypeConfidence { get; set; }

    /// <summary>
    /// Product/application name
    /// </summary>
    public string? ProductName { get; set; }

    /// <summary>
    /// Product version
    /// </summary>
    public string? ProductVersion { get; set; }

    /// <summary>
    /// Publisher/manufacturer
    /// </summary>
    public string? Publisher { get; set; }

    /// <summary>
    /// Product description
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// MSI Product Code (GUID)
    /// </summary>
    public string? MsiProductCode { get; set; }

    /// <summary>
    /// MSI Upgrade Code (GUID)
    /// </summary>
    public string? MsiUpgradeCode { get; set; }

    /// <summary>
    /// MSI Package Code (GUID)
    /// </summary>
    public string? MsiPackageCode { get; set; }

    /// <summary>
    /// Default installation directory
    /// </summary>
    public string? DefaultInstallDirectory { get; set; }

    /// <summary>
    /// Suggested silent install command line arguments
    /// </summary>
    public string? SuggestedSilentInstallArgs { get; set; }

    /// <summary>
    /// Suggested silent uninstall command line
    /// </summary>
    public string? SuggestedSilentUninstallArgs { get; set; }

    /// <summary>
    /// Whether the installer requires admin/elevation
    /// </summary>
    public bool RequiresElevation { get; set; }

    /// <summary>
    /// Whether the file is digitally signed
    /// </summary>
    public bool IsSigned { get; set; }

    /// <summary>
    /// Digital signature subject (signer name)
    /// </summary>
    public string? SignatureSubject { get; set; }

    /// <summary>
    /// Digital signature issuer
    /// </summary>
    public string? SignatureIssuer { get; set; }

    /// <summary>
    /// Whether the signature is valid and trusted
    /// </summary>
    public bool SignatureValid { get; set; }

    /// <summary>
    /// Signature timestamp (if present)
    /// </summary>
    public DateTime? SignatureTimestamp { get; set; }

    /// <summary>
    /// File size in bytes
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// SHA256 hash of the file
    /// </summary>
    public string? Sha256Hash { get; set; }

    /// <summary>
    /// List of registry keys the installer may create
    /// </summary>
    public List<string> PotentialRegistryKeys { get; set; } = new();

    /// <summary>
    /// List of files the installer may create
    /// </summary>
    public List<string> PotentialFiles { get; set; } = new();

    /// <summary>
    /// List of directories the installer may create
    /// </summary>
    public List<string> PotentialDirectories { get; set; } = new();

    /// <summary>
    /// MSI features (for MSI installers)
    /// </summary>
    public List<MsiFeatureInfo> MsiFeatures { get; set; } = new();

    /// <summary>
    /// MSI properties
    /// </summary>
    public Dictionary<string, string> MsiProperties { get; set; } = new();

    /// <summary>
    /// Any warnings generated during analysis
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Size optimization recommendations
    /// </summary>
    public List<SizeOptimizationRecommendation> SizeOptimizations { get; set; } = new();
}

/// <summary>
/// Information about an MSI feature
/// </summary>
public class MsiFeatureInfo
{
    public string Name { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int Level { get; set; }
    public string? Parent { get; set; }
}

/// <summary>
/// A recommendation for reducing package size
/// </summary>
public class SizeOptimizationRecommendation
{
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long PotentialSavingsBytes { get; set; }
    public string? SuggestedAction { get; set; }
}
