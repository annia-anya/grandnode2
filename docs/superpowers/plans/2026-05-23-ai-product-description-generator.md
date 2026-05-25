# AI Product Description Generator Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a "Generate with AI" button to the product edit page in the admin panel that uses Claude to generate a full product description from the product name, category, and attributes.

**Architecture:** A thin `IAiDescriptionService` interface (in `Grand.Business.Core`) backed by `AiDescriptionService` (in `Grand.Business.Common`) that calls Claude via `Anthropic.SDK`. A new `[HttpPost] GenerateDescription` action on `ProductController` delegates to the service and returns JSON. A Razor partial renders the button + preview panel; JS wires it to TinyMCE.

**Tech Stack:** ASP.NET Core 10, `Anthropic.SDK` 3.8.2 NuGet package, MSTest + Moq for tests, TinyMCE (already in admin), plain JS (no new framework).

**Spec:** `docs/superpowers/specs/2026-05-23-ai-product-description-generator-design.md`

---

## File Map

| File | Action |
|---|---|
| `Directory.Packages.props` | Add `Anthropic.SDK` version |
| `src/Business/Grand.Business.Common/Grand.Business.Common.csproj` | Add `Anthropic.SDK` package reference |
| `src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs` | **Create** — service interface |
| `src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs` | **Create** — Claude API implementation |
| `src/Business/Grand.Business.Common/Startup/StartupApplication.cs` | Register `IAiDescriptionService` |
| `src/Tests/Grand.Business.Common.Tests/Services/Common/AiDescriptionServiceTests.cs` | **Create** — service unit tests |
| `src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs` | **Create** — request DTO |
| `src/Web/Grand.Web.Admin/Controllers/ProductController.cs` | Add `GenerateDescription` action + inject service |
| `src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerGenerateDescriptionTests.cs` | **Create** — controller action tests |
| `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/_GenerateDescriptionPanel.cshtml` | **Create** — button + preview UI |
| `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/CreateOrUpdate.Info.cshtml` | Render the partial after `FullDescription` field |
| `src/Web/Grand.Web/appsettings.json` | Add `"Anthropic": { "ApiKey": "" }` |

---

## Task 1: Add Anthropic.SDK Package + Service Interface

**Files:**
- Modify: `Directory.Packages.props`
- Modify: `src/Business/Grand.Business.Common/Grand.Business.Common.csproj`
- Create: `src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs`

- [ ] **Step 1: Add package version to central package management**

Open `Directory.Packages.props`. Add this line inside the existing `<ItemGroup>`, in alphabetical order after `"Azure.Monitor.OpenTelemetry.AspNetCore"`:

```xml
<PackageVersion Include="Anthropic.SDK" Version="3.8.2" />
```

- [ ] **Step 2: Reference the package in Grand.Business.Common**

Open `src/Business/Grand.Business.Common/Grand.Business.Common.csproj`. Add inside the existing `<ItemGroup>` with other `PackageReference` entries:

```xml
<PackageReference Include="Anthropic.SDK" />
```

- [ ] **Step 3: Create the service interface**

Create file `src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs`:

```csharp
namespace Grand.Business.Core.Interfaces.Common;

public interface IAiDescriptionService
{
    Task<string> GenerateDescriptionAsync(
        string productName,
        string categoryName,
        IEnumerable<string> attributes,
        CancellationToken cancellationToken = default);
}
```

- [ ] **Step 4: Verify the solution still builds**

```bash
cd "src/Business/Grand.Business.Core"
dotnet build
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 5: Commit**

```bash
git add Directory.Packages.props \
  src/Business/Grand.Business.Common/Grand.Business.Common.csproj \
  src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs
git commit -m "feat: add IAiDescriptionService interface and Anthropic.SDK package"
```

---

## Task 2: Implement AiDescriptionService + Unit Tests

**Files:**
- Create: `src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs`
- Create: `src/Tests/Grand.Business.Common.Tests/Services/Common/AiDescriptionServiceTests.cs`

- [ ] **Step 1: Write the failing test first**

Create `src/Tests/Grand.Business.Common.Tests/Services/Common/AiDescriptionServiceTests.cs`:

```csharp
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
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
            req => { capturedBody = req.Content?.ReadAsStringAsync().Result; });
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
    private readonly Action<HttpRequestMessage>? _onRequest;

    public FakeHttpMessageHandler(string responseJson, Action<HttpRequestMessage>? onRequest = null)
    {
        _responseJson = responseJson;
        _onRequest = onRequest;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _onRequest?.Invoke(request);
        var response = new HttpResponseMessage(HttpStatusCode.OK) {
            Content = new StringContent(_responseJson, Encoding.UTF8, "application/json")
        };
        return Task.FromResult(response);
    }
}
```

- [ ] **Step 2: Run the test to confirm it fails (class not found)**

```bash
dotnet test src/Tests/Grand.Business.Common.Tests/Grand.Business.Common.Tests.csproj \
  --filter "FullyQualifiedName~AiDescriptionServiceTests" -v minimal
```

Expected: Build error — `AiDescriptionService` not found.

- [ ] **Step 3: Implement AiDescriptionService**

Create `src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs`:

```csharp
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
             Category: {string.IsNullOrWhiteSpace(categoryName) ? "N/A" : categoryName}
             Attributes: {attributeText}
             """;

        var httpClient = _httpClientFactory.CreateClient("anthropic");
        var client = new AnthropicClient(apiKey, httpClient);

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
```

- [ ] **Step 4: Run the tests and confirm they pass**

```bash
dotnet test src/Tests/Grand.Business.Common.Tests/Grand.Business.Common.Tests.csproj \
  --filter "FullyQualifiedName~AiDescriptionServiceTests" -v minimal
```

Expected: 4 tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs \
  src/Tests/Grand.Business.Common.Tests/Services/Common/AiDescriptionServiceTests.cs
git commit -m "feat: implement AiDescriptionService with Claude API"
```

---

## Task 3: Request DTO + Controller Action + Controller Tests

**Files:**
- Create: `src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs`
- Modify: `src/Web/Grand.Web.Admin/Controllers/ProductController.cs`
- Create: `src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerGenerateDescriptionTests.cs`

- [ ] **Step 1: Create the request DTO**

Create `src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs`:

```csharp
namespace Grand.Web.Admin.Models.Catalog;

public class GenerateDescriptionRequest
{
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public List<string> Attributes { get; set; } = new();
}
```

- [ ] **Step 2: Write the failing controller tests**

Create `src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerGenerateDescriptionTests.cs`:

```csharp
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
        var result = await _controller.GenerateDescription(request);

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
        var result = await _controller.GenerateDescription(request);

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
        var result = await _controller.GenerateDescription(request);

        // Assert
        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
    }
}
```

- [ ] **Step 3: Create the factory helper for the test**

Create `src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerFactory.cs`:

```csharp
using Grand.Business.Core.Interfaces.Catalog.Products;
using Grand.Business.Core.Interfaces.Common;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Business.Core.Interfaces.Common.Security;
using Grand.Business.Core.Interfaces.ExportImport;
using Grand.Business.Core.Interfaces.Storage;
using Grand.Web.Admin.Controllers;
using Grand.Web.AdminShared.Interfaces;
using Moq;

namespace Grand.Web.Admin.Tests.Controllers;

internal static class ProductControllerFactory
{
    public static ProductController CreateWithAiService(IAiDescriptionService aiService)
    {
        return new ProductController(
            new Mock<IProductViewModelService>().Object,
            new Mock<IProductService>().Object,
            new Mock<IInventoryManageService>().Object,
            new Mock<ILanguageService>().Object,
            new Mock<ITranslationService>().Object,
            new Mock<IProductReservationService>().Object,
            new Mock<IAuctionService>().Object,
            new Mock<IDateTimeService>().Object,
            new Mock<IPermissionService>().Object,
            new Mock<IEnumTranslationService>().Object,
            aiService);
    }
}
```

- [ ] **Step 4: Run the tests to confirm they fail (action not found)**

```bash
dotnet test src/Tests/Grand.Web.Admin.Tests/Grand.Web.Admin.Tests.csproj \
  --filter "FullyQualifiedName~ProductControllerGenerateDescriptionTests" -v minimal
```

Expected: Build error — `GenerateDescription` action not found on `ProductController`.

- [ ] **Step 5: Add IAiDescriptionService to ProductController and implement the action**

Open `src/Web/Grand.Web.Admin/Controllers/ProductController.cs`.

Add `IAiDescriptionService` to the using section at the top:
```csharp
using Grand.Business.Core.Interfaces.Common;
using Grand.Web.Admin.Models.Catalog;
```

Add to the constructor parameters (after `IEnumTranslationService enumTranslationService`):
```csharp
IAiDescriptionService aiDescriptionService
```

Add to the fields region:
```csharp
private readonly IAiDescriptionService _aiDescriptionService;
```

Add the assignment in the constructor body:
```csharp
_aiDescriptionService = aiDescriptionService;
```

Add the action method inside the `#region Methods` section (at the end, before the closing `#endregion`):

```csharp
#region AI Description

[HttpPost]
public async Task<IActionResult> GenerateDescription([FromBody] GenerateDescriptionRequest request)
{
    if (string.IsNullOrWhiteSpace(request.ProductName))
        return BadRequest(new { error = "Product name is required." });

    try
    {
        var description = await _aiDescriptionService.GenerateDescriptionAsync(
            request.ProductName,
            request.CategoryName,
            request.Attributes);
        return Ok(new { description });
    }
    catch (Exception ex)
    {
        return BadRequest(new { error = ex.Message });
    }
}

#endregion
```

- [ ] **Step 6: Run the tests and confirm they pass**

```bash
dotnet test src/Tests/Grand.Web.Admin.Tests/Grand.Web.Admin.Tests.csproj \
  --filter "FullyQualifiedName~ProductControllerGenerateDescriptionTests" -v minimal
```

Expected: 3 tests pass.

- [ ] **Step 7: Commit**

```bash
git add src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs \
  src/Web/Grand.Web.Admin/Controllers/ProductController.cs \
  src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerGenerateDescriptionTests.cs \
  src/Tests/Grand.Web.Admin.Tests/Controllers/ProductControllerFactory.cs
git commit -m "feat: add GenerateDescription action to ProductController"
```

---

## Task 4: Razor Partial + View Wiring

**Files:**
- Create: `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/_GenerateDescriptionPanel.cshtml`
- Modify: `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/CreateOrUpdate.Info.cshtml`

- [ ] **Step 1: Create the Razor partial**

Create `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/_GenerateDescriptionPanel.cshtml`:

```cshtml
@inject Microsoft.Extensions.Configuration.IConfiguration Configuration
@{
    var apiKey = Configuration["Anthropic:ApiKey"];
    if (string.IsNullOrWhiteSpace(apiKey)) { return; }
}

<div class="form-group" id="ai-description-panel">
    <div class="col-md-3 col-sm-3">
        <label class="control-label"></label>
    </div>
    <div class="col-md-9 col-sm-9">
        <button type="button" id="btn-generate-description" class="btn blue">
            <i class="fa fa-magic"></i> Generate with AI
        </button>
        <span id="ai-description-error" class="text-danger" style="display:none; margin-left:10px;"></span>

        <div id="ai-description-preview" style="display:none; margin-top:10px;">
            <div class="well">
                <textarea id="ai-description-text" class="form-control" rows="6" readonly
                          style="background:#f9f9f9; resize:vertical;"></textarea>
            </div>
            <button type="button" id="btn-use-description" class="btn green">
                <i class="fa fa-check"></i> Use this description
            </button>
            <button type="button" id="btn-discard-description" class="btn default" style="margin-left:5px;">
                Discard
            </button>
        </div>
    </div>
</div>

<script>
(function () {
    document.getElementById('btn-generate-description').addEventListener('click', function () {
        var btn = this;
        var errorEl = document.getElementById('ai-description-error');
        var previewEl = document.getElementById('ai-description-preview');
        var textEl = document.getElementById('ai-description-text');

        // Read form values
        var productName = (document.getElementById('Name') || {}).value || '';
        var categoryName = '';
        var categoryEl = document.querySelector('.category-selected-name');
        if (categoryEl) categoryName = categoryEl.textContent.trim();

        var attributes = [];
        document.querySelectorAll('.product-attribute-value').forEach(function (el) {
            var val = el.value || el.textContent;
            if (val && val.trim()) attributes.push(val.trim());
        });

        // Reset UI
        errorEl.style.display = 'none';
        previewEl.style.display = 'none';
        btn.disabled = true;
        btn.innerHTML = '<i class="fa fa-spinner fa-spin"></i> Generating…';

        fetch('/Admin/Product/GenerateDescription', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getAntiForgeryToken() },
            body: JSON.stringify({ productName: productName, categoryName: categoryName, attributes: attributes })
        })
        .then(function (r) { return r.json().then(function (d) { return { ok: r.ok, data: d }; }); })
        .then(function (res) {
            if (res.ok && res.data.description) {
                textEl.value = res.data.description;
                previewEl.style.display = 'block';
            } else {
                errorEl.textContent = (res.data && res.data.error) || 'Failed to generate description.';
                errorEl.style.display = 'inline';
            }
        })
        .catch(function () {
            errorEl.textContent = 'Network error. Please try again.';
            errorEl.style.display = 'inline';
        })
        .finally(function () {
            btn.disabled = false;
            btn.innerHTML = '<i class="fa fa-magic"></i> Generate with AI';
        });
    });

    document.getElementById('btn-use-description').addEventListener('click', function () {
        var text = document.getElementById('ai-description-text').value;
        var editor = (typeof tinymce !== 'undefined') ? tinymce.get('FullDescription') : null;
        if (editor) {
            editor.setContent(text);
        } else {
            var textarea = document.getElementById('FullDescription');
            if (textarea) textarea.value = text;
        }
        document.getElementById('ai-description-preview').style.display = 'none';
    });

    document.getElementById('btn-discard-description').addEventListener('click', function () {
        document.getElementById('ai-description-preview').style.display = 'none';
    });

    function getAntiForgeryToken() {
        var el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }
})();
</script>
```

- [ ] **Step 2: Render the partial in CreateOrUpdate.Info.cshtml after the FullDescription field**

Open `src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/CreateOrUpdate.Info.cshtml`.

Find the block (around line 572–578):
```cshtml
            <div class="form-group">
                <admin-label asp-for="FullDescription"/>
                <div class="col-md-9 col-sm-9">
                    <admin-input asp-for="FullDescription" asp-template="Editor"/>
                    <span asp-validation-for="FullDescription"></span>
                </div>
            </div>
```

Add the partial render immediately after it:
```cshtml
            <partial name="Partials/_GenerateDescriptionPanel" />
```

- [ ] **Step 3: Build the admin project to confirm no Razor errors**

```bash
dotnet build src/Web/Grand.Web.Admin/Grand.Web.Admin.csproj
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 4: Commit**

```bash
git add "src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/_GenerateDescriptionPanel.cshtml" \
  "src/Web/Grand.Web.Admin/Areas/Admin/Views/Product/Partials/CreateOrUpdate.Info.cshtml"
git commit -m "feat: add AI generate description panel to product edit view"
```

---

## Task 5: Config, DI Registration + Full Build Verification

**Files:**
- Modify: `src/Web/Grand.Web/appsettings.json`
- Modify: `src/Business/Grand.Business.Common/Startup/StartupApplication.cs`

- [ ] **Step 1: Add Anthropic config section to appsettings.json**

Open `src/Web/Grand.Web/appsettings.json`. Add the following top-level section (alongside existing sections like `ConnectionStrings`):

```json
"Anthropic": {
  "ApiKey": ""
}
```

- [ ] **Step 2: Register the service in StartupApplication.cs**

Open `src/Business/Grand.Business.Common/Startup/StartupApplication.cs`.

Add the using at the top:
```csharp
using Grand.Business.Common.Services.Common;
using Grand.Business.Core.Interfaces.Common;
```

In `ConfigureServices`, add a call to a new registration method:
```csharp
RegisterAiServices(services);
```

Add the method at the bottom of the class:
```csharp
private static void RegisterAiServices(IServiceCollection serviceCollection)
{
    serviceCollection.AddHttpClient("anthropic");
    serviceCollection.AddScoped<IAiDescriptionService, AiDescriptionService>();
}
```

- [ ] **Step 3: Run the full test suite to confirm nothing is broken**

```bash
dotnet test src/Tests/Grand.Business.Common.Tests/Grand.Business.Common.Tests.csproj -v minimal
dotnet test src/Tests/Grand.Web.Admin.Tests/Grand.Web.Admin.Tests.csproj -v minimal
```

Expected: All tests pass.

- [ ] **Step 4: Full solution build**

```bash
dotnet build GrandNode.sln
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 5: Commit**

```bash
git add src/Web/Grand.Web/appsettings.json \
  src/Business/Grand.Business.Common/Startup/StartupApplication.cs
git commit -m "feat: register AiDescriptionService and add Anthropic config"
```

---

## Manual Smoke Test Checklist

Before marking the feature complete, verify end-to-end in the running app:

- [ ] Set a real `Anthropic:ApiKey` value in `src/Web/Grand.Web/appsettings.json`
- [ ] Start the app: `.\start-dev.ps1 -SkipMongo -SkipVue` (MongoDB already running)
- [ ] Log in at `https://localhost:5001/admin` (admin@grandnode.com / Admin1234!)
- [ ] Navigate to **Catalog → Products**, open any product
- [ ] Confirm **"Generate with AI"** button appears below the Full Description field
- [ ] Click **Generate with AI** — spinner shows, then preview panel appears with text
- [ ] Click **Use this description** — TinyMCE editor populates with the generated text
- [ ] Click **Save** — confirm the description persists after page reload
- [ ] Remove the API key from config, reload — confirm the button is **not rendered**
- [ ] Restore the key, trigger a network error (e.g. wrong key) — confirm error message appears inline
