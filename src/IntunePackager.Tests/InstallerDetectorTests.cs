using IntunePackager.Core.Analysis;
using Xunit;

namespace IntunePackager.Tests;

public class InstallerDetectorTests
{
    [Theory]
    [InlineData(InstallerType.Msi, "/qn /norestart")]
    [InlineData(InstallerType.InnoSetup, "/VERYSILENT /NORESTART /SP-")]
    [InlineData(InstallerType.Nsis, "/S")]
    [InlineData(InstallerType.WixBurn, "/quiet /norestart")]
    public void GetSuggestedSilentArgs_ReturnsExpectedArgs(InstallerType type, string expected)
    {
        var args = InstallerDetector.GetSuggestedSilentArgs(type);
        Assert.Equal(expected, args);
    }

    [Theory]
    [InlineData(InstallerType.Msi, "/qn /norestart")]
    [InlineData(InstallerType.InnoSetup, "/VERYSILENT /NORESTART")]
    [InlineData(InstallerType.Nsis, "/S")]
    [InlineData(InstallerType.WixBurn, "/quiet /norestart /uninstall")]
    public void GetSuggestedUninstallArgs_ReturnsExpectedArgs(InstallerType type, string expected)
    {
        var args = InstallerDetector.GetSuggestedUninstallArgs(type);
        Assert.Equal(expected, args);
    }
}
