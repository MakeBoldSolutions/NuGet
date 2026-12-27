using WebSpark.Bootswatch.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.Bootswatch.Tests;

/// <summary>
/// Tests for StyleModel functionality across all target frameworks
/// </summary>
[TestClass]
public class StyleModelTests
{
    [TestMethod]
    public void StyleModel_ShouldInitialize_WithDefaultValues()
    {
        // Act
        var styleModel = new StyleModel();

        // Assert
        Assert.IsNotNull(styleModel);
    }

    [TestMethod]
    [DataRow("cerulean", "Cerulean")]
    [DataRow("cosmo", "Cosmo")]
    [DataRow("darkly", "Darkly")]
    [DataRow("flatly", "Flatly")]
    public void StyleModel_ShouldStore_ThemeNames(string themeName, string displayName)
    {
        // Arrange
        var styleModel = new StyleModel
        {
            name = themeName,
            description = displayName
        };

        // Assert
        Assert.AreEqual(themeName, styleModel.name);
        Assert.AreEqual(displayName, styleModel.description);
    }
}
