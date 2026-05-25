using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using Grand.Business.Core.Interfaces.Common;
using Microsoft.Extensions.Configuration;

namespace Grand.Business.Common.Services.Common;

public class AiDescriptionService : IAiDescriptionService
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;

    public AiDescriptionService(IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<string> GenerateDescriptionAsync(
        string productName,
        string categoryName,
        IEnumerable<string> attributes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var apiKey = _configuration["Anthropic:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Anthropic API key is not configured.");

        var attributeList = attributes.ToList();
        var attributeText = attributeList.Count > 0
            ? string.Join(", ", attributeList)
            : "N/A";

        var prompt =
            $"""
             You are a professional e-commerce copywriter.
             Write a compelling product description for the following item.
             Use 2-3 short paragraphs. Focus on benefits, not just features.
             Do not include a title. Return plain text only.

             Product: {productName}
             Category: {(string.IsNullOrWhiteSpace(categoryName) ? "N/A" : categoryName)}
             Attributes: {attributeText}
             """;

        var httpClient = _httpClientFactory.CreateClient("anthropic");
        using var client = new AnthropicClient(new APIAuthentication(apiKey), httpClient);

        var response = await client.Messages.GetClaudeMessageAsync(
            new MessageParameters {
                Model = "claude-sonnet-4-6",
                MaxTokens = 1024,
                Messages = [new Message(RoleType.User, prompt)]
            }, cancellationToken);

        var text = response.Content
            .OfType<TextContent>()
            .FirstOrDefault()?.Text;

        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("No description was generated.");

        return text;
    }
}
