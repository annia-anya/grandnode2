using Grand.Business.Core.Interfaces.Common;
using Grand.Web.Admin.Controllers;
using Grand.Web.Admin.Models.Catalog;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace Grand.Web.Admin.Tests.Controllers;

[TestClass]
public class ProductControllerGenerateDescriptionTests
{
    private Mock<IAiDescriptionService> _aiServiceMock = null!;
    private ProductController _controller = null!;

    [TestInitialize]
    public void Init()
    {
        _aiServiceMock = new Mock<IAiDescriptionService>();
        _controller = ProductControllerFactory.CreateWithAiService(_aiServiceMock.Object);
    }

    [TestMethod]
    public async Task GenerateDescription_ReturnsDescription_WhenServiceSucceeds()
    {
        // Arrange
        _aiServiceMock
            .Setup(s => s.GenerateDescriptionAsync("Widget", "Electronics", It.IsAny<IEnumerable<string>>(), default))
            .ReturnsAsync("Great product description.");

        var request = new GenerateDescriptionRequest {
            ProductName = "Widget",
            CategoryName = "Electronics",
            Attributes = ["Red", "Large"]
        };

        // Act
        var result = await _controller.GenerateDescription(request, CancellationToken.None);

        // Assert
        var ok = result as OkObjectResult;
        Assert.IsNotNull(ok);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.IsTrue(json.Contains("Great product description."));
    }

    [TestMethod]
    public async Task GenerateDescription_Returns400_WhenProductNameEmpty()
    {
        // Arrange
        var request = new GenerateDescriptionRequest { ProductName = "", CategoryName = "Electronics" };

        // Act
        var result = await _controller.GenerateDescription(request, CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
        _aiServiceMock.Verify(s => s.GenerateDescriptionAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), default), Times.Never);
    }

    [TestMethod]
    public async Task GenerateDescription_Returns400_WhenServiceThrows()
    {
        // Arrange
        _aiServiceMock
            .Setup(s => s.GenerateDescriptionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), default))
            .ThrowsAsync(new InvalidOperationException("API key not configured."));

        var request = new GenerateDescriptionRequest { ProductName = "Widget", CategoryName = "Electronics" };

        // Act
        var result = await _controller.GenerateDescription(request, CancellationToken.None);

        // Assert
        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
    }
}
