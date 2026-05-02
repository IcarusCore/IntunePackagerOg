using Microsoft.EntityFrameworkCore;
using IntunePackager.Core.Database.Models;

namespace IntunePackager.Core.Database;

/// <summary>
/// Seeds and updates the built-in application templates at runtime.
/// Uses a stable key (Name + IsBuiltIn) to support adding new templates
/// across upgrades without colliding with user-created ones.
/// </summary>
public static class TemplateSeeder
{
    public static async Task EnsureBuiltInTemplatesAsync(
        PackageDbContext context,
        CancellationToken cancellationToken = default)
    {
        var existingByName = await context.AppTemplates
            .Where(t => t.IsBuiltIn)
            .ToDictionaryAsync(t => t.Name, cancellationToken);

        var seedDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var seeds = BuiltInTemplates(seedDate);

        var added = 0;
        foreach (var seed in seeds)
        {
            if (existingByName.ContainsKey(seed.Name))
                continue;

            seed.Id = 0;
            context.AppTemplates.Add(seed);
            added++;
        }

        if (added > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static IEnumerable<AppTemplate> BuiltInTemplates(DateTime seedDate) =>
    [
        new AppTemplate
        {
            Name = "Google Chrome",
            Description = "Google Chrome browser - Enterprise MSI installer",
            Publisher = "Google LLC",
            Category = "Browser",
            ExpectedInstallerType = "MSI",
            SourceFilePatterns = "googlechromestandaloneenterprise*.msi,GoogleChromeEnterpriseBundle*.zip",
            DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart ALLUSERS=1",
            DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart",
            ExpectedInstallLocation = "%ProgramFiles%\\Google\\Chrome\\Application",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Google\\\\Chrome\\\\Application\\\\chrome.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\App Paths\\\\chrome.exe\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the Enterprise MSI installer from https://chromeenterprise.google/browser/download/",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Mozilla Firefox",
            Description = "Mozilla Firefox browser - Enterprise MSI installer",
            Publisher = "Mozilla",
            Category = "Browser",
            ExpectedInstallerType = "MSI",
            SourceFilePatterns = "Firefox Setup*.msi,Firefox*.msi",
            DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart",
            DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart",
            ExpectedInstallLocation = "%ProgramFiles%\\Mozilla Firefox",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Mozilla Firefox\\\\firefox.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Mozilla\\\\Mozilla Firefox\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the MSI installer from https://www.mozilla.org/en-US/firefox/enterprise/",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "7-Zip",
            Description = "7-Zip file archiver",
            Publisher = "Igor Pavlov",
            Category = "Utility",
            ExpectedInstallerType = "MSI",
            SourceFilePatterns = "7z*.msi",
            DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart",
            DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart",
            ExpectedInstallLocation = "%ProgramFiles%\\7-Zip",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\7-Zip\\\\7zFM.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\7-Zip\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Download MSI from https://www.7-zip.org/download.html",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Notepad++",
            Description = "Notepad++ text editor",
            Publisher = "Notepad++ Team",
            Category = "Development",
            ExpectedInstallerType = "EXE-NSIS",
            SourceFilePatterns = "npp.*.Installer*.exe",
            DefaultInstallCommandLine = "\"<installer>\" /S",
            DefaultUninstallCommandLine = "\"%ProgramFiles%\\Notepad++\\uninstall.exe\" /S",
            ExpectedInstallLocation = "%ProgramFiles%\\Notepad++",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Notepad++\\\\notepad++.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Notepad++\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "The installer uses NSIS. Silent switch is /S",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Visual Studio Code",
            Description = "Microsoft Visual Studio Code editor",
            Publisher = "Microsoft Corporation",
            Category = "Development",
            ExpectedInstallerType = "EXE-InnoSetup",
            SourceFilePatterns = "VSCodeSetup*.exe,VSCodeUserSetup*.exe",
            DefaultInstallCommandLine = "\"<installer>\" /VERYSILENT /NORESTART /MERGETASKS=!runcode,addcontextmenufiles,addcontextmenufolders,associatewithfiles,addtopath",
            DefaultUninstallCommandLine = "\"%ProgramFiles%\\Microsoft VS Code\\unins000.exe\" /VERYSILENT /NORESTART",
            ExpectedInstallLocation = "%ProgramFiles%\\Microsoft VS Code",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Microsoft VS Code\\\\Code.exe\", \"%LocalAppData%\\\\Programs\\\\Microsoft VS Code\\\\Code.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Uninstall\\\\{EA457B21-F73E-494C-ACAB-524FDE069978}_is1\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the System Installer (not User Installer) for machine-wide deployment.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Adobe Acrobat Reader DC",
            Description = "Adobe Acrobat Reader DC PDF viewer",
            Publisher = "Adobe Inc.",
            Category = "Document",
            ExpectedInstallerType = "EXE",
            SourceFilePatterns = "AcroRdrDC*.exe,readerdc*.exe",
            DefaultInstallCommandLine = "\"<installer>\" /sAll /rs /msi EULA_ACCEPT=YES",
            DefaultUninstallCommandLine = "msiexec /x {AC76BA86-7AD7-1033-7B44-AC0F074E4100} /qn",
            ExpectedInstallLocation = "%ProgramFiles%\\Adobe\\Acrobat DC\\Reader",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Adobe\\\\Acrobat DC\\\\Reader\\\\AcroRd32.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Adobe\\\\Acrobat Reader\\\\DC\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the Enterprise installer from Adobe Admin Console. The /sAll switch enables silent mode.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "VLC Media Player",
            Description = "VLC media player",
            Publisher = "VideoLAN",
            Category = "Media",
            ExpectedInstallerType = "EXE-NSIS",
            SourceFilePatterns = "vlc-*-win*.exe",
            DefaultInstallCommandLine = "\"<installer>\" /S /L=1033",
            DefaultUninstallCommandLine = "\"%ProgramFiles%\\VideoLAN\\VLC\\uninstall.exe\" /S",
            ExpectedInstallLocation = "%ProgramFiles%\\VideoLAN\\VLC",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\VideoLAN\\\\VLC\\\\vlc.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\VideoLAN\\\\VLC\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "NSIS installer. /L=1033 sets English language.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "PuTTY",
            Description = "PuTTY SSH client",
            Publisher = "Simon Tatham",
            Category = "Utility",
            ExpectedInstallerType = "MSI",
            SourceFilePatterns = "putty-*-installer.msi",
            DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart",
            DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart",
            ExpectedInstallLocation = "%ProgramFiles%\\PuTTY",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\PuTTY\\\\putty.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\SimonTatham\\\\PuTTY\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the MSI installer for enterprise deployment.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "WinSCP",
            Description = "WinSCP SFTP/SCP client",
            Publisher = "Martin Prikryl",
            Category = "Utility",
            ExpectedInstallerType = "EXE-InnoSetup",
            SourceFilePatterns = "WinSCP-*-Setup.exe",
            DefaultInstallCommandLine = "\"<installer>\" /VERYSILENT /NORESTART /ALLUSERS",
            DefaultUninstallCommandLine = "\"%ProgramFiles%\\WinSCP\\unins000.exe\" /VERYSILENT /NORESTART",
            ExpectedInstallLocation = "%ProgramFiles%\\WinSCP",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\WinSCP\\\\WinSCP.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Uninstall\\\\winscp3_is1\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Inno Setup installer. Use /ALLUSERS for machine-wide install.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Git for Windows",
            Description = "Git version control client",
            Publisher = "The Git Development Community",
            Category = "Development",
            ExpectedInstallerType = "EXE-InnoSetup",
            SourceFilePatterns = "Git-*-64-bit.exe,Git-*-32-bit.exe",
            DefaultInstallCommandLine = "\"<installer>\" /VERYSILENT /NORESTART /NOCANCEL /SP- /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /COMPONENTS=\"icons,ext\\reg\\shellhere,assoc,assoc_sh\"",
            DefaultUninstallCommandLine = "\"%ProgramFiles%\\Git\\unins000.exe\" /VERYSILENT /NORESTART",
            ExpectedInstallLocation = "%ProgramFiles%\\Git",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Git\\\\bin\\\\git.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\GitForWindows\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Inno Setup installer with many component options.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Microsoft 365 Apps",
            Description = "Microsoft 365 Apps for enterprise (formerly Office 365 ProPlus)",
            Publisher = "Microsoft Corporation",
            Category = "Productivity",
            ExpectedInstallerType = "EXE",
            SourceFilePatterns = "setup.exe,OfficeDeploymentTool*.exe",
            DefaultInstallCommandLine = "setup.exe /configure configuration.xml",
            DefaultUninstallCommandLine = "setup.exe /configure uninstall.xml",
            ExpectedInstallLocation = "%ProgramFiles%\\Microsoft Office\\root\\Office16",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Microsoft Office\\\\root\\\\Office16\\\\WINWORD.EXE\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Microsoft\\\\Office\\\\ClickToRun\\\\Configuration\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the Office Deployment Tool. Pair the setup.exe with a configuration.xml in the source folder.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
        new AppTemplate
        {
            Name = "Zoom",
            Description = "Zoom desktop client (MSI installer)",
            Publisher = "Zoom Video Communications, Inc.",
            Category = "Communication",
            ExpectedInstallerType = "MSI",
            SourceFilePatterns = "ZoomInstaller*.msi,Zoom*.msi",
            DefaultInstallCommandLine = "msiexec /i \"<installer>\" /qn /norestart ZoomAutoUpdate=true",
            DefaultUninstallCommandLine = "msiexec /x {ProductCode} /qn /norestart",
            ExpectedInstallLocation = "%ProgramFiles%\\Zoom\\bin",
            DetectionFilePathsJson = "[\"%ProgramFiles%\\\\Zoom\\\\bin\\\\Zoom.exe\"]",
            DetectionRegistryPathsJson = "[\"HKLM\\\\SOFTWARE\\\\Zoom\\\\ZoomUMX\"]",
            IsBuiltIn = true,
            IsActive = true,
            PackagingNotes = "Use the MSI from https://zoom.us/download?os=win for managed deployments.",
            CreatedAt = seedDate,
            UpdatedAt = seedDate,
        },
    ];
}
