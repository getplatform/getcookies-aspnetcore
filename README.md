# GetCookies for ASP.NET Core & Blazor (`GetCookies.AspNetCore`)

GDPR, ePrivacy, and CCPA/CPRA cookie consent management and live cookie declaration for **ASP.NET Core MVC, Razor Pages, Minimal APIs, and Blazor** (`.NET 6.0`, `.NET 8.0`, and `.NET 9.0+`), featuring **Google Consent Mode v2**, **Microsoft UET Consent Mode**, **automatic third-party tracker blocking**, **CSP script nonce forwarding**, and **Global Privacy Control (`Sec-GPC`)** detection.

## Installation

```bash
dotnet add package GetCookies.AspNetCore
```

## Quick Start

### 1. Configure `appsettings.json`

```json
{
  "GetCookies": {
    "DomainId": "YOUR_GETCOOKIES_DOMAIN_UUID",
    "EnableAutoBlocking": true,
    "EnableUetConsentMode": true,
    "AutoInjectHeadScript": true,
    "DeclarationLayout": "accordion"
  }
}
```

### 2. Register in `Program.cs`

```csharp
using GetCookies.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.AddGetCookies(builder.Configuration);

var app = builder.Build();
app.UseGetCookies(); // Optional: populates HttpContext.Items["GetCookies.AspNetCore.GpcDetected"]
app.MapRazorPages();
app.Run();
```

With `AutoInjectHeadScript = true` (default), `GetCookies.AspNetCore` automatically prepends the synchronous, optimizer-safe GetCookies loader script as the **first element in `<head>`** on every Razor layout (excluding `/swagger`, `/_framework`, `/_blazor`, and any custom `ExcludedPathPrefixes`).

If you prefer manual placement in `_Layout.cshtml` or Blazor `App.razor`:

```razor
@addTagHelper *, GetCookies.AspNetCore

<!-- Manual Razor TagHelper in <head>: -->
<getcookies-head />

<!-- Blazor SSR / App.razor component: -->
<GetCookies.AspNetCore.Blazor.GetCookiesHead />
```

## Live Cookie Declaration (Paid Plans: Starter+)

Embed an **always-updated legal cookie list** directly on your Privacy or Cookie Policy page so your site stays GDPR & ePrivacy compliant automatically after every scan (available on paid GetCookies plans: Starter+):

```razor
@addTagHelper *, GetCookies.AspNetCore

<!-- Server-rendered HTML (SEO-friendly, zero layout shift, cached in IMemoryCache): -->
<getcookies-declaration layout="accordion" />

<!-- Custom layout (accordion | table | cards | flat), columns, or language: -->
<getcookies-declaration language="no" layout="table" columns="name,provider,duration,description" />

<!-- Client-side JS embed widget: -->
<getcookies-declaration mode="embed" layout="cards" />

<!-- Re-open cookie preferences button (GDPR Art. 7(3)): -->
<getcookies-preferences-button label="Cookie settings" class="footer-cookie-btn" />
```

## Paid Mode Admin Studio (`<getcookies-admin-studio />`)

Drop the self-contained Admin Studio TagHelper into your authenticated admin settings page:

```razor
<getcookies-admin-studio />
```

- **1-Click Connect**: Captures `DomainId` and `PluginToken` (`gcpat_...`) automatically.
- **1-Click "Match My Site's Design"** (`MatchSiteStyleAsync`): Extracts your site's palette, font, and corner radius and applies them to your live banner (Paid Mode).
- **Custom Banner Styling** (`UpdateAppearanceAsync`): Customize colors, layout (`box|banner|bar`), position, and border radius directly from your admin page (Paid Mode).
- **Cookie Visibility Selection** (`UpdateDeclarationSettingsAsync`): Toggle which detected cookies appear in `<getcookies-declaration />` and automatically invalidate `IMemoryCache`.
- **Free / Unconnected Mode**: Displays a locked **Paid Mode Preview** with detected cookies and an **"Activate Paid Mode on GetCookies.co →"** CTA.

## CSP Nonce Support

Store your per-request Content Security Policy script nonce in `HttpContext.Items["CspNonce"]` (configurable via `CspNonceHttpContextItemKey`). Both the `<head>` loader script and embed declaration script automatically attach `nonce="..."`.

## Links

- Website & Dashboard: [https://getcookies.co](https://getcookies.co)
- Documentation: [https://getcookies.co/docs](https://getcookies.co/docs)
- Issues: [https://github.com/getplatform/getcookies-aspnetcore/issues](https://github.com/getplatform/getcookies-aspnetcore/issues)
- License: MIT
