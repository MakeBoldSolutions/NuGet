using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.Bootswatch.Model;
using WebSpark.Bootswatch.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.Bootswatch.Tests;

/// <summary>
/// Tests for StyleCache service across all target frameworks
/// </summary>
[TestClass]
public class StyleCacheTests
{
    [TestMethod]
    public void StyleCache_ShouldInitialize()
    {
        // Arrange
        var serviceProvider = CreateServiceProvider();

        // Act
        var styleCache = new StyleCache(serviceProvider);

        // Assert
        styleCache.Should().NotBeNull();
    }

    [TestMethod]
    public void GetAllStyles_ShouldReturnList()
    {
        // Arrange
        var serviceProvider = CreateServiceProvider();
        var styleCache = new StyleCache(serviceProvider);

        // Act
        var styles = styleCache.GetAllStyles();

        // Assert
        styles.Should().NotBeNull();
        styles.Should().BeOfType<List<Model.StyleModel>>();
    }

    [TestMethod]
    public void GetStyle_WithNonExistentName_ShouldReturnEmptyModel()
    {
        // Arrange
        var serviceProvider = CreateServiceProvider();
        var styleCache = new StyleCache(serviceProvider);

        // Act
        var style = styleCache.GetStyle("nonexistent-theme");

        // Assert
        style.Should().NotBeNull();
    }

    [TestMethod]
    [DataRow("mom")]
    [DataRow("texecon")]
    public async Task GetStyle_RemovedThemeName_ResolvesToYeti(string name)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IStyleProvider>(_ => new FixedStyleProvider("Darkly", "Yeti"));
        var styleCache = new StyleCache(services.BuildServiceProvider());
        await styleCache.LoadStyles();

        var style = styleCache.GetStyle(name);

        style.name.Should().Be("Yeti");
    }

    private sealed class FixedStyleProvider(params string[] names) : IStyleProvider
    {
        public Task<IEnumerable<StyleModel>> GetAsync() =>
            Task.FromResult(names.Select(n => new StyleModel { name = n }));

        public Task<StyleModel> GetAsync(string name) =>
            Task.FromResult(new StyleModel { name = name });
    }

    private static IServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<StyleCache>();
        return services.BuildServiceProvider();
    }
}
