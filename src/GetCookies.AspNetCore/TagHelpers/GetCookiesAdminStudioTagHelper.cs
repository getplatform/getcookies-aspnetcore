using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.AspNetCore.TagHelpers;

/// <summary>
/// Self-contained Admin Studio TagHelper (<c>&lt;getcookies-admin-studio /&gt;</c>) for ASP.NET Core / Blazor admin pages.
/// Provides 1-Click Connect, Paid Mode 1-Click "Match My Site's Design", custom banner styling,
/// and dynamic Cookie Page (<c>&lt;getcookies-declaration /&gt;</c>) per-cookie visibility controls,
/// or a locked Paid Mode preview with upgrade CTA on Free/unconnected sites.
/// </summary>
[HtmlTargetElement("getcookies-admin-studio")]
public sealed class GetCookiesAdminStudioTagHelper : TagHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = false
    };

    private readonly IGetCookiesClient _client;
    private readonly IOptions<GetCookiesOptions> _options;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GetCookiesAdminStudioTagHelper(
        IGetCookiesClient client,
        IOptions<GetCookiesOptions> options,
        IHttpContextAccessor httpContextAccessor)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext? ViewContext { get; set; }

    [HtmlAttributeName("domain-id")]
    public string? DomainId { get; set; }

    [HtmlAttributeName("api-key")]
    public string? ApiKey { get; set; }

    [HtmlAttributeName("plugin-token")]
    public string? PluginToken { get; set; }

    [HtmlAttributeName("api-url")]
    public string? ApiUrl { get; set; }

    [HtmlAttributeName("site-url")]
    public string? SiteUrl { get; set; }

    [HtmlAttributeName("language")]
    public string? Language { get; set; }

    [HtmlAttributeName("platform")]
    public string Platform { get; set; } = "aspnetcore";

    [HtmlAttributeName("declaration-snippet")]
    public string DeclarationSnippet { get; set; } = "<getcookies-declaration />";

    [HtmlAttributeName("preview-paid-mode")]
    public bool? PreviewPaidMode { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        if (context is null) throw new ArgumentNullException(nameof(context));
        if (output is null) throw new ArgumentNullException(nameof(output));

        output.TagName = null;

        var opts = _options.Value;
        var httpContext = ViewContext?.HttpContext ?? _httpContextAccessor.HttpContext;
        var cancellationToken = httpContext?.RequestAborted ?? CancellationToken.None;

        var effectiveDomainId = !string.IsNullOrWhiteSpace(DomainId) ? DomainId!.Trim() : opts.DomainId.Trim();
        var effectiveToken = !string.IsNullOrWhiteSpace(PluginToken)
            ? PluginToken!.Trim()
            : (!string.IsNullOrWhiteSpace(ApiKey) ? ApiKey!.Trim() : opts.ResolveApiToken());
        var effectiveApiUrl = (!string.IsNullOrWhiteSpace(ApiUrl)
            ? ApiUrl!.Trim()
            : (string.IsNullOrWhiteSpace(opts.ApiUrl) ? "https://getcookies.co" : opts.ApiUrl.Trim())).TrimEnd('/');
        var effectiveLang = HeadScriptBuilder.ResolveLanguage(Language, opts);
        var effectivePlatform = string.IsNullOrWhiteSpace(Platform) ? "aspnetcore" : Platform.Trim();
        var effectiveSnippet = string.IsNullOrWhiteSpace(DeclarationSnippet) ? "<getcookies-declaration />" : DeclarationSnippet.Trim();

        GetCookiesPluginStatus? status = null;
        if (!string.IsNullOrWhiteSpace(effectiveDomainId))
        {
            try
            {
                status = await _client.GetPluginStatusAsync(effectiveLang, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                status = null;
            }
        }

        var isPaid = PreviewPaidMode ?? (status?.PaidMode == true);
        var nonce = HeadScriptBuilder.ResolveCspNonce(httpContext, opts);
        var nonceAttr = string.IsNullOrWhiteSpace(nonce) ? string.Empty : $" nonce=\"{WebUtility.HtmlEncode(nonce)}\"";
        var studioId = "gc-studio-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        var html = BuildStudioMarkup(
            studioId,
            effectiveDomainId,
            effectiveToken,
            effectiveApiUrl,
            SiteUrl?.Trim() ?? string.Empty,
            effectiveLang,
            effectivePlatform,
            effectiveSnippet,
            isPaid,
            status,
            nonceAttr);

        output.Content.SetHtmlContent(html);
    }

    internal static string BuildStudioMarkup(
        string studioId,
        string domainId,
        string token,
        string apiUrl,
        string siteUrl,
        string language,
        string platform,
        string declarationSnippet,
        bool isPaid,
        GetCookiesPluginStatus? status,
        string nonceAttr)
    {
        var appearance = status?.Appearance ?? new GetCookiesAppearance();
        var cookies = status?.Declaration?.Cookies ?? new List<GetCookiesDetectedCookie>();
        var displayCookies = cookies.Count > 0 ? cookies : BuildSamplePreviewCookies();
        var visibleCount = cookies.Count > 0 ? cookies.Count(c => c.Visible) : displayCookies.Count(c => c.Visible);
        var totalCount = cookies.Count > 0 ? cookies.Count : displayCookies.Count;
        var declLayout = status?.Declaration?.Layout ?? status?.DeclarationSummary.Layout ?? "accordion";
        var upgradeUrl = !string.IsNullOrWhiteSpace(status?.Urls.Upgrade)
            ? status!.Urls.Upgrade
            : (!string.IsNullOrWhiteSpace(domainId)
                ? $"https://getcookies.co/billing?domain={Uri.EscapeDataString(domainId)}&utm_source=cms_plugin"
                : $"https://getcookies.co/pricing?utm_source={Uri.EscapeDataString(platform)}_plugin");
        var widgetEditorUrl = !string.IsNullOrWhiteSpace(status?.Urls.WidgetEditor)
            ? status!.Urls.WidgetEditor
            : (!string.IsNullOrWhiteSpace(domainId) ? $"https://getcookies.co/domains/{Uri.EscapeDataString(domainId)}/widget" : "https://getcookies.co");
        var declEditorUrl = !string.IsNullOrWhiteSpace(status?.Urls.DeclarationEditor)
            ? status!.Urls.DeclarationEditor
            : (!string.IsNullOrWhiteSpace(domainId) ? $"https://getcookies.co/domains/{Uri.EscapeDataString(domainId)}/cookie-declaration" : "https://getcookies.co");

        var bootstrapJson = JsonSerializer.Serialize(new
        {
            studioId,
            domainId,
            token,
            apiUrl,
            siteUrl,
            language,
            platform,
            declarationSnippet,
            paidMode = isPaid,
            planTier = status?.PlanTier ?? "free",
            appearance,
            declarationLayout = declLayout,
            cookies,
            urls = new { upgrade = upgradeUrl, widgetEditor = widgetEditorUrl, declarationEditor = declEditorUrl }
        }, JsonOptions).Replace("</", "<\\/");

        var sb = new StringBuilder();
        sb.AppendLine($"<style{nonceAttr}>");
        sb.AppendLine($".gc-studio{{font-family:system-ui,-apple-system,Segoe UI,Roboto,sans-serif;max-width:960px;color:#111827;background:#fff;border:1px solid #e5e7eb;border-radius:14px;padding:18px;box-shadow:0 1px 2px rgba(15,23,42,.05),0 8px 24px -8px rgba(15,23,42,.08);display:grid;gap:16px}}");
        sb.AppendLine($".gc-studio *{{box-sizing:border-box}}");
        sb.AppendLine($".gc-studio-head{{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:10px}}");
        sb.AppendLine($".gc-studio-badge{{display:inline-flex;align-items:center;padding:4px 12px;border-radius:999px;font-size:12px;font-weight:700}}");
        sb.AppendLine($".gc-badge-paid{{background:#ecfdf5;color:#065f46;border:1px solid #a7f3d0}}");
        sb.AppendLine($".gc-badge-free{{background:#fef3c7;color:#92400e;border:1px solid #fde68a}}");
        sb.AppendLine($".gc-hero{{background:linear-gradient(135deg,#f0f9ff 0%,#eef2ff 100%);border:1px solid #c7d2fe;border-radius:10px;padding:14px;display:grid;gap:8px}}");
        sb.AppendLine($".gc-hero h3{{margin:0;font-size:15px;color:#1e1b4b}}");
        sb.AppendLine($".gc-hero p{{margin:0;font-size:13px;color:#3730a3}}");
        sb.AppendLine($".gc-panel{{background:#f9fafb;border:1px solid #e5e7eb;border-radius:10px;padding:14px;display:grid;gap:12px}}");
        sb.AppendLine($".gc-panel h4{{margin:0;font-size:14px;font-weight:700}}");
        sb.AppendLine($".gc-grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:12px}}");
        sb.AppendLine($".gc-field{{display:grid;gap:4px}}");
        sb.AppendLine($".gc-field label{{font-size:12px;font-weight:600;color:#374151}}");
        sb.AppendLine($".gc-input,.gc-select{{min-height:40px;padding:0 12px;border:1px solid #d1d5db;border-radius:8px;background:#fff;font-size:13px;width:100%}}");
        sb.AppendLine($".gc-mono{{font-family:ui-monospace,SFMono-Regular,Menlo,monospace}}");
        sb.AppendLine($".gc-row{{display:flex;flex-wrap:wrap;align-items:center;gap:10px}}");
        sb.AppendLine($".gc-btn{{display:inline-flex;align-items:center;justify-content:center;gap:6px;min-height:40px;padding:0 16px;border-radius:8px;font-size:13px;font-weight:600;cursor:pointer;text-decoration:none;border:1px solid transparent;transition:background-color 150ms ease,border-color 150ms ease,transform 120ms ease,box-shadow 150ms ease}}");
        sb.AppendLine($".gc-btn:active:not(:disabled){{transform:scale(0.96)}}");
        sb.AppendLine($".gc-btn:disabled{{opacity:.55;cursor:not-allowed}}");
        sb.AppendLine($".gc-btn-primary{{background:#1b264f;color:#fff}}");
        sb.AppendLine($".gc-btn-primary:hover:not(:disabled){{background:#27366d}}");
        sb.AppendLine($".gc-btn-cta{{background:#0f766e;color:#fff}}");
        sb.AppendLine($".gc-btn-cta:hover:not(:disabled){{background:#0d9488}}");
        sb.AppendLine($".gc-btn-ghost{{background:#fff;color:#111827;border-color:#d1d5db}}");
        sb.AppendLine($".gc-btn-ghost:hover:not(:disabled){{background:#f3f4f6}}");
        sb.AppendLine($".gc-counter{{font-weight:700;font-size:13px;color:#1b264f;font-variant-numeric:tabular-nums}}");
        sb.AppendLine($".gc-cookie-list{{max-height:280px;overflow-y:auto;border:1px solid #e5e7eb;border-radius:10px;background:#fff}}");
        sb.AppendLine($".gc-cookie-item{{display:grid;grid-template-columns:auto 1fr auto;align-items:center;gap:12px;min-height:44px;padding:10px 14px;border-bottom:1px solid #f3f4f6;cursor:pointer}}");
        sb.AppendLine($".gc-cookie-item:last-child{{border-bottom:none}}");
        sb.AppendLine($".gc-preview-banner{{padding:14px;border:1px solid rgba(15,23,42,.12);box-shadow:0 6px 18px -6px rgba(15,23,42,.16);display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px}}");
        sb.AppendLine($".gc-locked{{border:1px dashed #cbd5e1;border-radius:10px;padding:14px;background:linear-gradient(180deg,#f8fafc 0%,#f1f5f9 100%);display:grid;gap:12px}}");
        sb.AppendLine($".gc-color-pair{{display:flex;align-items:center;gap:8px}}");
        sb.AppendLine($".gc-color-pair input[type=color]{{width:40px;height:40px;padding:2px;border:1px solid #d1d5db;border-radius:8px;background:#fff;cursor:pointer}}");
        sb.AppendLine($".gc-msg{{font-size:13px;color:#065f46;min-height:18px}}");
        sb.AppendLine($".gc-msg.err{{color:#b91c1c}}");
        sb.AppendLine("</style>");

        sb.AppendLine($"<section id=\"{WebUtility.HtmlEncode(studioId)}\" class=\"gc-studio\" data-getcookies-admin-studio=\"true\" data-paid-mode=\"{(isPaid ? "true" : "false")}\">");
        sb.AppendLine("  <div class=\"gc-studio-head\">");
        sb.AppendLine("    <div><strong style=\"font-size:16px;\">GetCookies Admin Studio</strong></div>");
        if (isPaid)
        {
            sb.AppendLine($"    <span class=\"gc-studio-badge gc-badge-paid\" data-gc-badge>Paid Mode Active ({WebUtility.HtmlEncode(status?.PlanTier ?? "starter")})</span>");
        }
        else
        {
            sb.AppendLine("    <span class=\"gc-studio-badge gc-badge-free\" data-gc-badge>Free / Preview Mode</span>");
        }
        sb.AppendLine("  </div>");

        sb.AppendLine("  <div class=\"gc-hero\">");
        sb.AppendLine("    <h3>Always-Updated Legal Cookie List on Your Cookie Page</h3>");
        sb.AppendLine("    <p>Publish an always-updated list of active cookies detected on your site so your Cookie Policy stays legally compliant (GDPR &amp; ePrivacy) automatically after every scan.</p>");
        sb.AppendLine("    <div class=\"gc-row\">");
        sb.AppendLine($"      <code class=\"gc-input gc-mono\" style=\"width:auto;display:inline-flex;align-items:center;\">{WebUtility.HtmlEncode(declarationSnippet)}</code>");
        sb.AppendLine($"      <button type=\"button\" class=\"gc-btn gc-btn-ghost\" data-gc-copy>{WebUtility.HtmlEncode("Copy Cookie Page Snippet")}</button>");
        sb.AppendLine("    </div>");
        sb.AppendLine("  </div>");

        sb.AppendLine("  <div class=\"gc-panel\">");
        sb.AppendLine("    <h4>Site Connection &amp; Plugin API Token</h4>");
        sb.AppendLine("    <div class=\"gc-grid\">");
        sb.AppendLine("      <div class=\"gc-field\">");
        sb.AppendLine($"        <label for=\"{studioId}-domain\">Domain ID</label>");
        sb.AppendLine($"        <input id=\"{studioId}-domain\" class=\"gc-input gc-mono\" type=\"text\" value=\"{WebUtility.HtmlEncode(domainId)}\" placeholder=\"1b4e28ba-2fa1-11d2-883f-0016d3cca427\" data-gc-domain />");
        sb.AppendLine("      </div>");
        sb.AppendLine("      <div class=\"gc-field\">");
        sb.AppendLine($"        <label for=\"{studioId}-token\">Plugin API Token (gcpat_... or olc_...)</label>");
        sb.AppendLine($"        <input id=\"{studioId}-token\" class=\"gc-input gc-mono\" type=\"password\" value=\"{WebUtility.HtmlEncode(token)}\" placeholder=\"Captured via 1-Click Connect or paste gcpat_...\" data-gc-token />");
        sb.AppendLine("      </div>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-row\">");
        sb.AppendLine($"      <button type=\"button\" class=\"gc-btn gc-btn-primary\" data-gc-connect>{(string.IsNullOrWhiteSpace(domainId) ? "Connect to GetCookies (1-Click)" : "Reconnect GetCookies (1-Click)")}</button>");
        sb.AppendLine("      <button type=\"button\" class=\"gc-btn gc-btn-ghost\" data-gc-refresh>Refresh Status</button>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-msg\" data-gc-status-msg></div>");
        sb.AppendLine("  </div>");

        // Paid Mode Controls Section
        sb.AppendLine($"  <div class=\"gc-panel\" data-gc-paid-section{(isPaid ? string.Empty : " hidden")}>");
        sb.AppendLine("    <div class=\"gc-studio-head\">");
        sb.AppendLine("      <h4>Paid Mode Studio — 1-Click Design Match &amp; Custom Banner Styling</h4>");
        sb.AppendLine($"      <a class=\"gc-btn gc-btn-ghost\" href=\"{WebUtility.HtmlEncode(widgetEditorUrl)}\" target=\"_blank\" rel=\"noopener\">Full Visual Editor ↗</a>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-row\">");
        sb.AppendLine("      <select class=\"gc-select\" style=\"max-width:210px;\" data-gc-palette-source>");
        sb.AppendLine("        <option value=\"page\">Match from page palette</option>");
        sb.AppendLine("        <option value=\"logo\">Match from site logo</option>");
        sb.AppendLine("      </select>");
        sb.AppendLine("      <button type=\"button\" class=\"gc-btn gc-btn-primary\" data-gc-match-style>Match My Site's Design</button>");
        sb.AppendLine("    </div>");
        sb.AppendLine($"    <div class=\"gc-preview-banner\" data-gc-banner-preview style=\"background:{WebUtility.HtmlEncode(appearance.BackgroundColor)};color:{WebUtility.HtmlEncode(appearance.TextColor)};border-radius:{appearance.BorderRadius}px;\">");
        sb.AppendLine("      <div><strong>We value your privacy</strong><div style=\"font-size:12px;opacity:.85;\">Live banner styling preview</div></div>");
        sb.AppendLine($"      <span class=\"gc-btn\" style=\"pointer-events:none;background:{WebUtility.HtmlEncode(appearance.ButtonColor)};color:{WebUtility.HtmlEncode(appearance.ButtonTextColor)};border-radius:{Math.Max(4, appearance.BorderRadius - 2)}px;\">Accept all</span>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-grid\">");
        sb.AppendLine("      <div class=\"gc-field\"><label>Layout</label><select class=\"gc-select\" data-gc-layout>" +
            OptionTag("box", "Box", appearance.Layout) + OptionTag("banner", "Banner", appearance.Layout) + OptionTag("bar", "Bar", appearance.Layout) + "</select></div>");
        sb.AppendLine("      <div class=\"gc-field\"><label>Position</label><select class=\"gc-select\" data-gc-position>" +
            OptionTag("bottom-left", "Bottom left", appearance.Position) + OptionTag("bottom-right", "Bottom right", appearance.Position) + OptionTag("bottom-center", "Bottom center", appearance.Position) + OptionTag("top", "Top", appearance.Position) + OptionTag("center", "Center", appearance.Position) + "</select></div>");
        sb.AppendLine($"      <div class=\"gc-field\"><label>Border radius (px)</label><input class=\"gc-input\" type=\"number\" min=\"0\" max=\"50\" value=\"{appearance.BorderRadius}\" data-gc-radius /></div>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-grid\">");
        AppendColorField(sb, "Primary color", "primary_color", appearance.PrimaryColor);
        AppendColorField(sb, "Background color", "background_color", appearance.BackgroundColor);
        AppendColorField(sb, "Text color", "text_color", appearance.TextColor);
        AppendColorField(sb, "Button color", "button_color", appearance.ButtonColor);
        AppendColorField(sb, "Button text color", "button_text_color", appearance.ButtonTextColor);
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-row\"><button type=\"button\" class=\"gc-btn gc-btn-cta\" data-gc-save-appearance>Save Banner Styling</button></div>");
        sb.AppendLine("    <hr style=\"border:none;border-top:1px solid #e5e7eb;width:100%;margin:4px 0;\" />");
        sb.AppendLine("    <div class=\"gc-studio-head\">");
        sb.AppendLine("      <h4>Dynamic Cookie Page &amp; Per-Cookie Visibility</h4>");
        sb.AppendLine($"      <a class=\"gc-btn gc-btn-ghost\" href=\"{WebUtility.HtmlEncode(declEditorUrl)}\" target=\"_blank\" rel=\"noopener\">Declaration Editor ↗</a>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-studio-head\">");
        sb.AppendLine("      <div class=\"gc-row\">");
        sb.AppendLine("        <select class=\"gc-select\" style=\"max-width:190px;\" data-gc-decl-layout>" +
            OptionTag("accordion", "Layout: Accordion", declLayout) + OptionTag("table", "Layout: Table", declLayout) + OptionTag("cards", "Layout: Cards", declLayout) + OptionTag("flat", "Layout: Flat", declLayout) + "</select>");
        sb.AppendLine("        <input class=\"gc-input\" style=\"max-width:220px;\" type=\"text\" placeholder=\"Filter cookies...\" data-gc-cookie-filter />");
        sb.AppendLine("      </div>");
        sb.AppendLine($"      <span class=\"gc-counter\" data-gc-cookie-counter>Showing {visibleCount} of {totalCount} detected cookies</span>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-cookie-list\" data-gc-cookie-list>");
        foreach (var cookie in cookies)
        {
            var key = string.IsNullOrWhiteSpace(cookie.VisibilityKey) ? $"{cookie.Name}|{cookie.Domain}" : cookie.VisibilityKey;
            sb.AppendLine($"      <label class=\"gc-cookie-item\">");
            sb.AppendLine($"        <input type=\"checkbox\" data-gc-cookie-key=\"{WebUtility.HtmlEncode(key)}\"{(cookie.Visible ? " checked" : string.Empty)} />");
            sb.AppendLine($"        <span><strong class=\"gc-mono\">{WebUtility.HtmlEncode(cookie.Name)}</strong> <span style=\"font-size:12px;color:#6b7280;\">· {WebUtility.HtmlEncode(cookie.Domain ?? "first-party")} · {WebUtility.HtmlEncode(cookie.CategoryLabel ?? cookie.Category ?? "uncategorized")}</span></span>");
            sb.AppendLine($"        <span style=\"font-size:12px;color:#6b7280;\">{WebUtility.HtmlEncode(cookie.Duration ?? "Session")}</span>");
            sb.AppendLine("      </label>");
        }
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-row\"><button type=\"button\" class=\"gc-btn gc-btn-cta\" data-gc-save-declaration>Save Cookie Page Settings</button></div>");
        sb.AppendLine("  </div>");

        // Free / Unconnected Paid Mode Preview Section
        sb.AppendLine($"  <div class=\"gc-locked\" data-gc-free-section{(!isPaid ? string.Empty : " hidden")}>");
        sb.AppendLine("    <div class=\"gc-studio-head\">");
        sb.AppendLine("      <div>");
        sb.AppendLine("        <span class=\"gc-studio-badge gc-badge-free\">Paid Mode Preview (Starter+)</span>");
        sb.AppendLine("        <p style=\"margin:6px 0 0 0;font-size:13px;color:#475569;\">Unlock <strong>Always-Updated Cookie Page</strong>, <strong>Per-Cookie Visibility Selection</strong>, <strong>1-Click Match My Site's Design</strong>, and <strong>Custom Banner Styling</strong>.</p>");
        sb.AppendLine("      </div>");
        sb.AppendLine($"      <a class=\"gc-btn gc-btn-cta\" href=\"{WebUtility.HtmlEncode(upgradeUrl)}\" target=\"_blank\" rel=\"noopener\" data-gc-upgrade-link>Activate Paid Mode on GetCookies.co →</a>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-grid\" style=\"opacity:.8;\">");
        sb.AppendLine("      <div class=\"gc-panel\"><h4>1-Click Match Site Design (Locked)</h4><button type=\"button\" class=\"gc-btn gc-btn-primary\" disabled>Match My Site's Design</button></div>");
        sb.AppendLine("      <div class=\"gc-panel\"><h4>Custom Banner Styling (Locked)</h4><div class=\"gc-row\"><span style=\"width:24px;height:24px;border-radius:6px;background:#1976d2;display:inline-block;\"></span><span style=\"width:24px;height:24px;border-radius:6px;background:#fff;border:1px solid #d1d5db;display:inline-block;\"></span><span style=\"width:24px;height:24px;border-radius:6px;background:#111827;display:inline-block;\"></span></div></div>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"gc-panel\">");
        sb.AppendLine("      <div class=\"gc-studio-head\"><h4>Detected Cookies Preview (Locked)</h4><span class=\"gc-counter\" data-gc-preview-counter>" + displayCookies.Count + " detected cookies preview</span></div>");
        sb.AppendLine("      <div class=\"gc-cookie-list\" data-gc-preview-list>");
        foreach (var cookie in displayCookies.Take(6))
        {
            sb.AppendLine("        <div class=\"gc-cookie-item\" style=\"cursor:not-allowed;\">");
            sb.AppendLine($"          <input type=\"checkbox\"{(cookie.Visible ? " checked" : string.Empty)} disabled />");
            sb.AppendLine($"          <span><strong class=\"gc-mono\">{WebUtility.HtmlEncode(cookie.Name)}</strong> <span style=\"font-size:12px;color:#6b7280;\">· {WebUtility.HtmlEncode(cookie.Domain ?? "first-party")} · {WebUtility.HtmlEncode(cookie.CategoryLabel ?? cookie.Category ?? "Necessary")}</span></span>");
            sb.AppendLine($"          <span style=\"font-size:12px;color:#6b7280;\">{WebUtility.HtmlEncode(cookie.Duration ?? "Session")}</span>");
            sb.AppendLine("        </div>");
        }
        sb.AppendLine("      </div>");
        sb.AppendLine("    </div>");
        sb.AppendLine("  </div>");
        sb.AppendLine("</section>");

        sb.AppendLine($"<script{nonceAttr}>");
        sb.AppendLine("(function(){");
        sb.AppendLine($"  var cfg={bootstrapJson};");
        sb.AppendLine("  var root=document.getElementById(cfg.studioId);if(!root)return;");
        sb.AppendLine("  var CONNECT_ORIGIN='https://getcookies.co';");
        sb.AppendLine("  var STORAGE_KEY='gc_studio_'+cfg.platform;");
        sb.AppendLine("  var STATE_KEY='gc_studio_state_'+cfg.platform;");
        sb.AppendLine("  var UUID_RE=/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i;");
        sb.AppendLine("  var domainInput=root.querySelector('[data-gc-domain]');");
        sb.AppendLine("  var tokenInput=root.querySelector('[data-gc-token]');");
        sb.AppendLine("  var msgEl=root.querySelector('[data-gc-status-msg]');");
        sb.AppendLine("  var paidSec=root.querySelector('[data-gc-paid-section]');");
        sb.AppendLine("  var freeSec=root.querySelector('[data-gc-free-section]');");
        sb.AppendLine("  var badgeEl=root.querySelector('[data-gc-badge]');");
        sb.AppendLine("  var cookies=Array.isArray(cfg.cookies)?cfg.cookies.slice():[];");
        sb.AppendLine("  function setMsg(t,isErr){if(!msgEl)return;msgEl.textContent=t||'';msgEl.className='gc-msg'+(isErr?' err':'');}");
        sb.AppendLine("  function getState(){var s=sessionStorage.getItem(STATE_KEY);if(s)return s;var b=new Uint8Array(16);crypto.getRandomValues(b);s=Array.from(b,function(x){return x.toString(16).padStart(2,'0');}).join('');sessionStorage.setItem(STATE_KEY,s);return s;}");
        sb.AppendLine("  var state=getState();");
        sb.AppendLine("  function saveLocal(){try{localStorage.setItem(STORAGE_KEY,JSON.stringify({domainId:domainInput.value.trim(),token:tokenInput.value.trim()}));}catch(e){}}");
        sb.AppendLine("  try{var saved=JSON.parse(localStorage.getItem(STORAGE_KEY)||'null');if(saved){if(!domainInput.value&&saved.domainId)domainInput.value=saved.domainId;if(!tokenInput.value&&saved.token)tokenInput.value=saved.token;}}catch(e){}");
        sb.AppendLine("  function authHeaders(){var h={'Accept':'application/json','Content-Type':'application/json'};var t=tokenInput.value.trim();if(t){h['Authorization']='Bearer '+t;h['X-API-Key']=t;}return h;}");
        sb.AppendLine("  function renderCookies(){var list=root.querySelector('[data-gc-cookie-list]');var counter=root.querySelector('[data-gc-cookie-counter]');var q=(root.querySelector('[data-gc-cookie-filter]').value||'').trim().toLowerCase();var vis=cookies.filter(function(c){return c.visible;}).length;if(counter)counter.textContent='Showing '+vis+' of '+cookies.length+' detected cookies';if(!list)return;list.innerHTML='';cookies.filter(function(c){return !q||String(c.name||'').toLowerCase().indexOf(q)!==-1||String(c.domain||'').toLowerCase().indexOf(q)!==-1;}).forEach(function(c){var row=document.createElement('label');row.className='gc-cookie-item';var cb=document.createElement('input');cb.type='checkbox';cb.checked=!!c.visible;cb.addEventListener('change',function(){c.visible=cb.checked;renderCookies();});var info=document.createElement('span');var strong=document.createElement('strong');strong.className='gc-mono';strong.textContent=c.name;var meta=document.createElement('span');meta.style.cssText='font-size:12px;color:#6b7280;';meta.textContent=' · '+(c.domain||'first-party')+' · '+(c.category_label||c.category||'uncategorized');info.appendChild(strong);info.appendChild(meta);var dur=document.createElement('span');dur.style.cssText='font-size:12px;color:#6b7280;';dur.textContent=c.duration||'Session';row.appendChild(cb);row.appendChild(info);row.appendChild(dur);list.appendChild(row);});}");
        sb.AppendLine("  function applyAppearance(a){if(!a)return;['primary_color','background_color','text_color','button_color','button_text_color'].forEach(function(k){var col=root.querySelector('[data-gc-color=\"'+k+'\"]');var hex=root.querySelector('[data-gc-hex=\"'+k+'\"]');if(col&&a[k])col.value=a[k];if(hex&&a[k])hex.value=a[k];});var lay=root.querySelector('[data-gc-layout]');if(lay&&a.layout)lay.value=a.layout;var pos=root.querySelector('[data-gc-position]');if(pos&&a.position)pos.value=a.position;var rad=root.querySelector('[data-gc-radius]');if(rad&&a.border_radius!==undefined)rad.value=a.border_radius;var pv=root.querySelector('[data-gc-banner-preview]');if(pv){if(a.background_color)pv.style.background=a.background_color;if(a.text_color)pv.style.color=a.text_color;if(a.border_radius!==undefined)pv.style.borderRadius=a.border_radius+'px';var pb=pv.querySelector('span');if(pb){if(a.button_color)pb.style.background=a.button_color;if(a.button_text_color)pb.style.color=a.button_text_color;}}}");
        sb.AppendLine("  function applyStatus(st){if(!st)return;var paid=!!st.paid_mode;root.setAttribute('data-paid-mode',paid?'true':'false');if(paidSec)paidSec.hidden=!paid;if(freeSec)freeSec.hidden=paid;if(badgeEl){badgeEl.textContent=paid?'Paid Mode Active ('+(st.plan_tier||'starter')+')':'Free / Preview Mode';badgeEl.className='gc-studio-badge '+(paid?'gc-badge-paid':'gc-badge-free');}if(st.appearance)applyAppearance(st.appearance);if(st.declaration&&Array.isArray(st.declaration.cookies)){cookies=st.declaration.cookies.slice();var dl=root.querySelector('[data-gc-decl-layout]');if(dl&&st.declaration.layout)dl.value=st.declaration.layout;renderCookies();}if(st.urls&&st.urls.upgrade){var ul=root.querySelector('[data-gc-upgrade-link]');if(ul)ul.href=st.urls.upgrade;}}");
        sb.AppendLine("  async function refresh(){var d=domainInput.value.trim();if(!d){setMsg('Enter or connect a Domain ID first.',true);return;}saveLocal();setMsg('Checking domain status...');try{var r=await fetch(cfg.apiUrl+'/api/v1/plugin/domains/'+encodeURIComponent(d)+'/status?language='+encodeURIComponent(cfg.language),{headers:authHeaders()});if(!r.ok)throw new Error('HTTP '+r.status);var st=await r.json();applyStatus(st);setMsg(st.paid_mode?'Paid Mode active ('+st.plan_tier+').':'Connected (Free plan preview).');}catch(e){setMsg('Could not load domain status: '+e.message,true);}}");
        sb.AppendLine("  root.querySelector('[data-gc-copy]').addEventListener('click',function(){var b=this;navigator.clipboard&&navigator.clipboard.writeText(cfg.declarationSnippet);b.textContent='Copied!';setTimeout(function(){b.textContent='Copy Cookie Page Snippet';},1500);});");
        sb.AppendLine("  root.querySelector('[data-gc-refresh]').addEventListener('click',refresh);");
        sb.AppendLine("  root.querySelector('[data-gc-connect]').addEventListener('click',function(){var qs=new URLSearchParams({platform:cfg.platform,site:(cfg.siteUrl||location.origin+'/'),callback:location.href.split('#')[0],state:state});var url=CONNECT_ORIGIN+'/connect-site?'+qs.toString();var w=window.open(url,'getcookies_connect','width=560,height=720,resizable=yes,scrollbars=yes');if(!w)location.href=url;});");
        sb.AppendLine("  window.addEventListener('message',function(ev){if(ev.origin!==CONNECT_ORIGIN||!ev.data||ev.data.type!=='getcookies:cms-connected'||ev.data.state!==state)return;var m=String(ev.data.domainId||'').match(UUID_RE);if(!m)return;domainInput.value=m[0].toLowerCase();if(ev.data.pluginToken)tokenInput.value=String(ev.data.pluginToken).trim();refresh();});");
        sb.AppendLine("  (function(){var p=new URLSearchParams(location.search);var m=String(p.get('gc_connected_domain_id')||'').match(UUID_RE);if(m&&p.get('gc_state')===state){domainInput.value=m[0].toLowerCase();var tk=p.get('gc_plugin_token');if(tk)tokenInput.value=tk.trim();p.delete('gc_connected_domain_id');p.delete('gc_plugin_token');p.delete('gc_state');var q=p.toString();history.replaceState({},'',location.pathname+(q?'?'+q:'')+location.hash);sessionStorage.removeItem(STATE_KEY);refresh();}})();");
        sb.AppendLine("  root.querySelector('[data-gc-cookie-filter]').addEventListener('input',renderCookies);");
        sb.AppendLine("  root.querySelectorAll('[data-gc-color]').forEach(function(col){col.addEventListener('input',function(){var k=col.getAttribute('data-gc-color');var hx=root.querySelector('[data-gc-hex=\"'+k+'\"]');if(hx)hx.value=col.value;});});");
        sb.AppendLine("  root.querySelectorAll('[data-gc-hex]').forEach(function(hx){hx.addEventListener('input',function(){var k=hx.getAttribute('data-gc-hex');var col=root.querySelector('[data-gc-color=\"'+k+'\"]');if(col&&/^#[0-9a-f]{6}$/i.test(hx.value))col.value=hx.value;});});");
        sb.AppendLine("  root.querySelector('[data-gc-match-style]').addEventListener('click',async function(){var d=domainInput.value.trim();if(!d)return;setMsg('Matching site design...');try{var r=await fetch(cfg.apiUrl+'/api/v1/plugin/domains/'+encodeURIComponent(d)+'/match-style',{method:'POST',headers:authHeaders(),body:JSON.stringify({url:cfg.siteUrl||location.origin+'/',palette_source:root.querySelector('[data-gc-palette-source]').value,apply:true})});var res=await r.json();if(!r.ok)throw new Error(res.detail||'HTTP '+r.status);applyAppearance(res.appearance);setMsg('1-Click Design Match applied!');}catch(e){setMsg(e.message,true);}});");
        sb.AppendLine("  root.querySelector('[data-gc-save-appearance]').addEventListener('click',async function(){var d=domainInput.value.trim();if(!d)return;var body={layout:root.querySelector('[data-gc-layout]').value,position:root.querySelector('[data-gc-position]').value,border_radius:Number(root.querySelector('[data-gc-radius]').value||0)};['primary_color','background_color','text_color','button_color','button_text_color'].forEach(function(k){var hx=root.querySelector('[data-gc-hex=\"'+k+'\"]');if(hx&&hx.value)body[k]=hx.value.trim();});try{var r=await fetch(cfg.apiUrl+'/api/v1/plugin/domains/'+encodeURIComponent(d)+'/appearance',{method:'PATCH',headers:authHeaders(),body:JSON.stringify(body)});var res=await r.json();if(!r.ok)throw new Error(res.detail||'HTTP '+r.status);applyAppearance(res.appearance);setMsg('Banner styling saved.');}catch(e){setMsg(e.message,true);}});");
        sb.AppendLine("  root.querySelector('[data-gc-save-declaration]').addEventListener('click',async function(){var d=domainInput.value.trim();if(!d)return;var hidden=cookies.filter(function(c){return !c.visible;}).map(function(c){return c.visibility_key||(c.name+'|'+(c.domain||''));});try{var r=await fetch(cfg.apiUrl+'/api/v1/plugin/domains/'+encodeURIComponent(d)+'/declaration',{method:'PUT',headers:authHeaders(),body:JSON.stringify({enabled:true,layout:root.querySelector('[data-gc-decl-layout]').value,hidden_cookies:hidden})});var res=await r.json();if(!r.ok)throw new Error(res.detail||'HTTP '+r.status);if(Array.isArray(res.cookies)){cookies=res.cookies;renderCookies();}setMsg('Cookie Page visibility saved.');}catch(e){setMsg(e.message,true);}});");
        sb.AppendLine("  if(cookies.length)renderCookies();");
        sb.AppendLine("})();");
        sb.AppendLine("</script>");
        return sb.ToString();
    }

    private static void AppendColorField(StringBuilder sb, string label, string key, string value)
    {
        var safeVal = string.IsNullOrWhiteSpace(value) ? "#1976d2" : value.Trim();
        sb.AppendLine("      <div class=\"gc-field\">");
        sb.AppendLine($"        <label>{WebUtility.HtmlEncode(label)}</label>");
        sb.AppendLine("        <div class=\"gc-color-pair\">");
        sb.AppendLine($"          <input type=\"color\" value=\"{WebUtility.HtmlEncode(safeVal)}\" data-gc-color=\"{key}\" />");
        sb.AppendLine($"          <input class=\"gc-input gc-mono\" type=\"text\" value=\"{WebUtility.HtmlEncode(safeVal)}\" data-gc-hex=\"{key}\" />");
        sb.AppendLine("        </div>");
        sb.AppendLine("      </div>");
    }

    private static string OptionTag(string value, string label, string selected)
    {
        var isSelected = string.Equals(value, selected, StringComparison.OrdinalIgnoreCase);
        return $"<option value=\"{WebUtility.HtmlEncode(value)}\"{(isSelected ? " selected" : string.Empty)}>{WebUtility.HtmlEncode(label)}</option>";
    }

    private static List<GetCookiesDetectedCookie> BuildSamplePreviewCookies() => new()
    {
        new GetCookiesDetectedCookie { Name = ".AspNetCore.Antiforgery", Domain = "yoursite.com", CategoryLabel = "Necessary", Duration = "Session", Visible = true },
        new GetCookiesDetectedCookie { Name = "_ga", Domain = ".yoursite.com", CategoryLabel = "Analytics", Duration = "2 years", Visible = true },
        new GetCookiesDetectedCookie { Name = "_fbp", Domain = ".yoursite.com", CategoryLabel = "Marketing", Duration = "90 days", Visible = false }
    };
}
