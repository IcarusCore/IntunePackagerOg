using IntunePackager.Core.Audit;
using IntunePackager.Core.Database;
using IntunePackager.Core.Database.Models;
using IntunePackager.Core.Templates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace IntunePackager.Tests;

public class TemplateServiceTests
{
    private static TemplateService CreateService()
    {
        var options = new DbContextOptionsBuilder<PackageDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var factory = new InMemoryFactory(options);

        var auditMock = new Mock<IAuditLogger>();
        return new TemplateService(NullLogger<TemplateService>.Instance, factory, auditMock.Object);
    }

    [Fact]
    public async Task CreateAndGetTemplate_RoundTrips()
    {
        var service = CreateService();
        var template = new AppTemplate
        {
            Name = "My App",
            Publisher = "Acme",
            Category = "Utility",
            ExpectedInstallerType = "MSI",
        };

        var created = await service.CreateTemplateAsync(template);
        Assert.True(created.Id > 0);
        Assert.False(created.IsBuiltIn);

        var fetched = await service.GetTemplateByIdAsync(created.Id);
        Assert.NotNull(fetched);
        Assert.Equal("My App", fetched!.Name);
    }

    [Fact]
    public async Task DeleteBuiltIn_ReturnsFalse()
    {
        var service = CreateService();
        var template = new AppTemplate { Name = "Built-in", IsBuiltIn = false };
        var created = await service.CreateTemplateAsync(template);

        // Manually mark as built-in (the service doesn't allow setting it via Create).
        var fetched = await service.GetTemplateByIdAsync(created.Id);
        fetched!.IsBuiltIn = true;
        await service.UpdateTemplateAsync(fetched);

        var deleted = await service.DeleteTemplateAsync(created.Id);
        Assert.False(deleted);
    }

    [Fact]
    public async Task FindMatchingTemplate_MatchesWildcard()
    {
        var service = CreateService();
        await service.CreateTemplateAsync(new AppTemplate
        {
            Name = "Foo",
            SourceFilePatterns = "Foo-*.exe",
            IsActive = true,
        });

        var match = await service.FindMatchingTemplateAsync("Foo-1.0.exe");
        Assert.NotNull(match);
        Assert.Equal("Foo", match!.Name);

        var noMatch = await service.FindMatchingTemplateAsync("Bar.exe");
        Assert.Null(noMatch);
    }

    [Fact]
    public async Task ExportImport_RoundTrips()
    {
        var service = CreateService();
        await service.CreateTemplateAsync(new AppTemplate { Name = "Export Me", IsActive = true });

        var json = await service.ExportTemplatesAsync();

        var service2 = CreateService();
        var imported = await service2.ImportTemplatesAsync(json);

        Assert.Equal(1, imported);
        var all = await service2.GetAllTemplatesAsync();
        Assert.Contains(all, t => t.Name == "Export Me" && !t.IsBuiltIn);
    }

    private class InMemoryFactory : IDbContextFactory<PackageDbContext>
    {
        private readonly DbContextOptions<PackageDbContext> _options;
        public InMemoryFactory(DbContextOptions<PackageDbContext> options) => _options = options;
        public PackageDbContext CreateDbContext() => new(_options);
    }
}
