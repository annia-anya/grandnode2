# AI Product Description Generator — Design Spec

**Date:** 2026-05-23  
**Status:** Approved  
**Feature:** Generate product descriptions using Claude AI from the GrandNode admin panel

---

## Overview

An "Generate with AI" button on the product edit page in the admin panel. When clicked, it sends the product name, category, and attributes to Claude and displays the generated description in a preview panel. The admin can accept it (copies into the TinyMCE description editor) or discard it.

---

## Architecture

### Approach

Thin `IAiDescriptionService` abstraction following the existing GrandNode pattern: interfaces in `Grand.Business.Core`, implementations in `Grand.Business.Common`. The admin controller action delegates immediately to the service — no business logic in the controller.

### Data Flow

```
Admin product edit page
  └── "Generate with AI" button (Razor partial)
        └── AJAX POST → /Admin/Product/GenerateDescription
              └── ProductController.GenerateDescription (thin)
                    └── IAiDescriptionService.GenerateDescriptionAsync(name, category, attributes)
                          └── AiDescriptionService → Claude API (claude-sonnet-4-6)
                                └── returns plain text description
  └── Preview panel appears below button
        └── "Use this description" → copies text into TinyMCE description field
```

---

## Components

### 1. Service Interface

**File:** `src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs`

```csharp
public interface IAiDescriptionService
{
    Task<string> GenerateDescriptionAsync(
        string productName,
        string categoryName,
        IEnumerable<string> attributes,
        CancellationToken cancellationToken = default);
}
```

### 2. Service Implementation

**File:** `src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs`

- Uses `Anthropic` SDK (`Anthropic.SDK` NuGet package)
- Reads `Anthropic:ApiKey` from `IConfiguration`
- If API key is null/empty, throws `InvalidOperationException`
- Calls `claude-sonnet-4-6` model with the prompt below
- Returns the first text content block as a plain string

**Claude Prompt:**

```
You are a professional e-commerce copywriter.
Write a compelling product description for the following item.
Use 2-3 short paragraphs. Focus on benefits, not just features.
Do not include a title. Return plain text only.

Product: {productName}
Category: {categoryName}
Attributes: {attributes joined by ", "}
```

### 3. Request DTO

**File:** `src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs`

```csharp
public class GenerateDescriptionRequest
{
    public string ProductName { get; set; }
    public string CategoryName { get; set; }
    public List<string> Attributes { get; set; } = new();
}
```

### 4. Controller Action

**File:** `src/Web/Grand.Web.Admin/Controllers/ProductController.cs` (new action)

```csharp
[HttpPost]
public async Task<IActionResult> GenerateDescription([FromBody] GenerateDescriptionRequest request)
```

- Returns `200 { "description": "..." }` on success
- Returns `400 { "error": "..." }` on any exception
- Validates that `ProductName` is not empty

### 5. Razor Partial

**File:** `src/Web/Grand.Web.Admin/Views/Product/_GenerateDescriptionPanel.cshtml`

- Renders only when `Anthropic:ApiKey` is configured (checked via `IConfiguration` injected into the view or passed via ViewBag)
- Contains: Generate button, spinner, preview textarea (read-only), "Use this description" button
- Preview panel and "Use this" button are hidden until a successful response arrives

### 6. JavaScript

Inline script in the product edit view (no new JS files — matches existing admin patterns):

1. Click "Generate" → disable button, show spinner
2. Read `ProductName`, `CategoryName`, attribute values from existing form fields
3. POST JSON to `/Admin/Product/GenerateDescription`
4. Success → show preview panel with returned text, show "Use this" button, re-enable Generate
5. "Use this" → write text into TinyMCE instance for the description field, hide preview panel
6. Error → show inline error message, re-enable Generate

### 7. Configuration

**File:** `src/Web/Grand.Web/appsettings.json`

```json
"Anthropic": {
  "ApiKey": ""
}
```

The API key is read at runtime. If absent or empty, the Generate button is not rendered.

### 8. DI Registration

**File:** `src/Business/Grand.Business.Common/Startup/CommonStartup.cs` (or equivalent registration file)

```csharp
services.AddScoped<IAiDescriptionService, AiDescriptionService>();
```

---

## Error Handling

| Scenario                           | Behavior                                               |
| ---------------------------------- | ------------------------------------------------------ |
| API key not configured             | Button not rendered                                    |
| Claude API timeout / network error | Controller returns 400 with error message shown inline |
| Claude returns empty response      | Controller returns 400 with "No description generated" |
| Product name empty                 | Controller returns 400 with validation error           |

---

## Testing

### Unit: `AiDescriptionServiceTests`

- Mock `HttpClient` via `HttpClientFactory` test double
- Assert prompt is built correctly from all three inputs
- Assert plain text is extracted and returned from Claude response
- Assert exception is thrown when API key is missing
- Assert exception propagates on HTTP error response

### Unit: `GenerateDescriptionControllerTests`

- Mock `IAiDescriptionService`
- Assert `200 { description }` on success
- Assert `400 { error }` when service throws
- Assert `400` when `ProductName` is empty

### Manual Smoke Test

1. Set `Anthropic:ApiKey` in `appsettings.json`
2. Start app via `.\start-dev.ps1`
3. Open any product in admin panel
4. Verify "Generate with AI" button appears below the description field
5. Fill in product name, select a category, add at least one attribute
6. Click Generate — confirm spinner appears, then preview panel populates
7. Click "Use this description" — confirm TinyMCE description field is populated
8. Submit the product form — confirm description is saved

---

## Files Changed / Created

| File                                                                          | Change                                     |
| ----------------------------------------------------------------------------- | ------------------------------------------ |
| `src/Business/Grand.Business.Core/Interfaces/Common/IAiDescriptionService.cs` | **New**                                    |
| `src/Business/Grand.Business.Common/Services/Common/AiDescriptionService.cs`  | **New**                                    |
| `src/Web/Grand.Web.Admin/Models/Catalog/GenerateDescriptionRequest.cs`        | **New**                                    |
| `src/Web/Grand.Web.Admin/Views/Product/_GenerateDescriptionPanel.cshtml`      | **New**                                    |
| `src/Web/Grand.Web.Admin/Controllers/ProductController.cs`                    | Add `GenerateDescription` action           |
| Product edit view (`.cshtml`)                                                 | Render `_GenerateDescriptionPanel` partial |
| `Grand.Business.Common` startup/DI registration                               | Register `AiDescriptionService`            |
| `src/Web/Grand.Web/appsettings.json`                                          | Add `Anthropic:ApiKey` config section      |
| `Grand.Business.Common.csproj`                                                | Add `Anthropic.SDK` NuGet reference        |

---

## Out of Scope

- Tone/style selection
- Generating short descriptions or meta descriptions
- Storing generation history
- Per-store API key configuration
- Streaming responses
