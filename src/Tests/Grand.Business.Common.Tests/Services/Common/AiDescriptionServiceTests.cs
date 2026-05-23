using Grand.Business.Common.Services.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Grand.Business.Common.Tests.Services.Common;

[TestClass]
public class AiDescriptionServiceTests
{
    private const string FakeApiKey = "test-api-key";

    private static IConfiguration BuildConfig(string? apiKey)
    {
        var dict = new Dictionary<string, string?>();
        if (apiKey != null)
            dict["Anthropic:ApiKey"] = apiKey;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    private static HttpClient BuildHttpClient(string responseJson)
    {
        var handler = new FakeHttpMessageHandler(responseJson);
        return new HttpClient(handler) { BaseAddress = new Uri("https://api.anthropic.com") };
    }

    private static Mock<IHttpClientFactory> BuildFactory(HttpClient client)
    {
        var mock = new Mock<IHttpClientFactory>();
        mock.Setup(f => f.CreateClient("anthropic")).Returns(client);
        return mock;
    }

    private static string BuildClaudeResponse(string text) =>
        JsonSerializer.Serialize(new {
            id = "msg_test",
            type = "message",
            role = "assistant",
            content = new[] { new { type = "text", text } },
            model = "claude-sonnet-4-6",
            stop_reason = "end_turn",
            usage = new { input_tokens = 10, output_tokens = 20 }
        });

    [TestMethod]
    public async Task GenerateDescriptionAsync_ReturnsTextFromClaude()
    {
        // Arrange
        var expectedText = "This is a great product.";
        var httpClient = BuildHttpClient(BuildClaudeResponse(expectedText));
        var factory = BuildFactory(httpClient);
        var config = BuildConfig(FakeApiKey);
        var sut = new AiDescriptionService(config, factory.Object);

        // Act
        var result = await sut.GenerateDescriptionAsync("Widget", "Electronics", new[] { "Red", "Large" });

        // Assert
        Assert.AreEqual(expectedText, result);
    }

    [TestMethod]
    public async Task GenerateDescriptionAsync_ThrowsWhenApiKeyMissing()
    {
        // Arrange
        var factory = new Mock<IHttpClientFactory>();
        var config = BuildConfig(null);
        var sut = new AiDescriptionService(config, factory.Object);

        // Act & Assert
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => sut.GenerateDescriptionAsync("Widget", "Electronics", []));
    }

    [TestMethod]
    public async Task GenerateDescriptionAsync_ThrowsWhenApiKeyEmpty()
    {
        // Arrange
        var factory = new Mock<IHttpClientFactory>();
        var config = BuildConfig("");
        var sut = new AiDescriptionService(config, factory.Object);

        // Act & Assert
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => sut.GenerateDescriptionAsync("Widget", "Electronics", []));
    }

    [TestMethod]
    public async Task GenerateDescriptionAsync_BuildsPromptFromAllInputs()
    {
        // Arrange
        string? capturedBody = null;
        var handler = new FakeHttpMessageHandler(
            BuildClaudeResponse("desc"),
            async req => { capturedBody = await req.Content!.ReadAsStringAsync(); });
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.anthropic.com") };
        var factory = BuildFactory(httpClient);
        var config = BuildConfig(FakeApiKey);
        var sut = new AiDescriptionService(config, factory.Object);

        // Act
        await sut.GenerateDescriptionAsync("Blue Widget", "Gadgets", new[] { "Waterproof", "Compact" });

        // Assert
        Assert.IsNotNull(capturedBody);
        Assert.IsTrue(capturedBody.Contains("Blue Widget"));
        Assert.IsTrue(capturedBody.Contains("Gadgets"));
        Assert.IsTrue(capturedBody.Contains("Waterproof"));
        Assert.IsTrue(capturedBody.Contains("Compact"));
    }
}

internal class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly string _responseJson;
    private readonly Func<HttpRequestMessage, Task>? _onRequest;

    public FakeHttpMessageHandler(string responseJson, Func<HttpRequestMessage, Task>? onRequest = null)
    {
        _responseJson = responseJson;
        _onRequest = onRequest;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_onRequest != null)
            await _onRequest(request);
        return new HttpResponseMessage(HttpStatusCode.OK) {
            Content = new StringContent(_responseJson, Encoding.UTF8, "application/json")
        };
    }
}
