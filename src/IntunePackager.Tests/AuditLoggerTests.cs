using IntunePackager.Core.Audit;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace IntunePackager.Tests;

public class AuditLoggerTests
{
    private static (AuditLogger Logger, IDbContextFactory<PackageDbContext> Factory) Create(bool auditEnabled = true)
    {
        var options = new DbContextOptionsBuilder<PackageDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var factory = new InMemoryFactory(options);
        var settings = new Mock<ISettingsService>();
        settings.Setup(s => s.GetBoolAsync(SettingKeys.EnableAuditLogging, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(auditEnabled);

        return (new AuditLogger(factory, settings.Object, NullLogger<AuditLogger>.Instance), factory);
    }

    [Fact]
    public async Task LogAsync_WritesEntry_WhenEnabled()
    {
        var (logger, factory) = Create(auditEnabled: true);

        await logger.LogAsync(AuditOperationType.PackageCreated, "test", entityName: "App1", entityId: 5);

        await using var context = factory.CreateDbContext();
        var entry = context.AuditLogs.Single();
        Assert.Equal(AuditOperationType.PackageCreated, entry.OperationType);
        Assert.Equal("test", entry.Description);
        Assert.Equal("App1", entry.EntityName);
        Assert.Equal(5, entry.EntityId);
        Assert.True(entry.IsSuccess);
    }

    [Fact]
    public async Task LogAsync_NoOp_WhenDisabled()
    {
        var (logger, factory) = Create(auditEnabled: false);

        await logger.LogAsync(AuditOperationType.SettingsChanged, "ignored");

        await using var context = factory.CreateDbContext();
        Assert.Empty(context.AuditLogs);
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsNewestFirst()
    {
        var (logger, _) = Create();

        await logger.LogAsync(AuditOperationType.PackageCreated, "first");
        await Task.Delay(10);
        await logger.LogAsync(AuditOperationType.PackageCreated, "second");

        var recent = await logger.GetRecentAsync();

        Assert.Equal(2, recent.Count);
        Assert.Equal("second", recent[0].Description);
    }

    private class InMemoryFactory : IDbContextFactory<PackageDbContext>
    {
        private readonly DbContextOptions<PackageDbContext> _options;
        public InMemoryFactory(DbContextOptions<PackageDbContext> options) => _options = options;
        public PackageDbContext CreateDbContext() => new(_options);
    }
}
