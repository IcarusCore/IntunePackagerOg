using IntunePackager.Core.Security;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace IntunePackager.Tests;

public class FileHasherTests
{
    private readonly FileHasher _hasher;

    public FileHasherTests()
    {
        var logger = Mock.Of<ILogger<FileHasher>>();
        _hasher = new FileHasher(logger);
    }

    [Fact]
    public void ComputeHash_WithByteArray_ReturnsCorrectHash()
    {
        // Arrange
        var data = "Hello, World!"u8.ToArray();
        var expectedHash = "dffd6021bb2bd5b0af676290809ec3a53191dd81c7f70a4b28688a362182986f";

        // Act
        var result = _hasher.ComputeHash(data);

        // Assert
        Assert.Equal(expectedHash, result);
    }

    [Fact]
    public void ComputeHash_WithEmptyArray_ReturnsEmptyHash()
    {
        // Arrange
        var data = Array.Empty<byte>();
        var expectedHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

        // Act
        var result = _hasher.ComputeHash(data);

        // Assert
        Assert.Equal(expectedHash, result);
    }
}

public class PathValidatorTests
{
    private readonly PathValidator _validator;

    public PathValidatorTests()
    {
        var logger = Mock.Of<ILogger<PathValidator>>();
        _validator = new PathValidator(logger);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ValidatePath_WithEmptyPath_ReturnsInvalid(string? path)
    {
        // Act
        var result = _validator.ValidatePath(path!);

        // Assert
        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("..\\..\\windows\\system32")]
    [InlineData("C:\\..\\..\\")]
    public void ValidatePath_WithPathTraversal_ReturnsInvalid(string path)
    {
        // Act
        var result = _validator.ValidatePath(path);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public void SanitizeFileName_RemovesInvalidCharacters()
    {
        // Arrange
        var fileName = "test<>file|name?.exe";

        // Act
        var result = _validator.SanitizeFileName(fileName);

        // Assert
        Assert.DoesNotContain("<", result);
        Assert.DoesNotContain(">", result);
        Assert.DoesNotContain("|", result);
        Assert.DoesNotContain("?", result);
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("PRN")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("LPT1")]
    public void SanitizeFileName_HandlesReservedNames(string fileName)
    {
        // Act
        var result = _validator.SanitizeFileName(fileName);

        // Assert
        Assert.StartsWith("_", result);
    }
}
