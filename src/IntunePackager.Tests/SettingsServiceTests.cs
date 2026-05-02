using IntunePackager.Core.Database;
using IntunePackager.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace IntunePackager.Tests;

public class SettingsServiceTests
{
    private static (SettingsService Service, IDbContextFactory<PackageDbContext> Factory) CreateService()
    {
        var options = new DbContextOptionsBuilder<PackageDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var factory = new InMemoryFactory(options);
        var service = new SettingsService(factory, NullLogger<SettingsService>.Instance);
        return (service, factory);
    }

    [Fact]
    public async Task GetStringAsync_MissingKey_ReturnsDefault()
    {
        var (service, _) = CreateService();
        var value = await service.GetStringAsync("missing", "fallback");
        Assert.Equal("fallback", value);
    }

    [Fact]
    public async Task SetAsync_PersistsValue()
    {
        var (service, _) = CreateService();
        await service.SetAsync("MyKey", "hello");
        var value = await service.GetStringAsync("MyKey");
        Assert.Equal("hello", value);
    }

    [Fact]
    public async Task SetAsync_OverwritesExisting()
    {
        var (service, _) = CreateService();
        await service.SetAsync("k", "v1");
        await service.SetAsync("k", "v2");
        var value = await service.GetStringAsync("k");
        Assert.Equal("v2", value);
    }

    [Fact]
    public async Task GetBoolAsync_RoundTrips()
    {
        var (service, _) = CreateService();
        await service.SetBoolAsync("flag", true);
        var value = await service.GetBoolAsync("flag", defaultValue: false);
        Assert.True(value);
    }

    [Fact]
    public async Task GetIntAsync_RoundTrips()
    {
        var (service, _) = CreateService();
        await service.SetIntAsync("count", 42);
        var value = await service.GetIntAsync("count", defaultValue: 0);
        Assert.Equal(42, value);
    }

    [Fact]
    public async Task SettingChanged_FiresOnSet()
    {
        var (service, _) = CreateService();
        var notified = false;
        service.SettingChanged += (_, key) => { if (key == "x") notified = true; };
        await service.SetAsync("x", "y");
        Assert.True(notified);
    }

    private class InMemoryFactory : IDbContextFactory<PackageDbContext>
    {
        private readonly DbContextOptions<PackageDbContext> _options;
        public InMemoryFactory(DbContextOptions<PackageDbContext> options) => _options = options;
        public PackageDbContext CreateDbContext() => new(_options);
    }
}
