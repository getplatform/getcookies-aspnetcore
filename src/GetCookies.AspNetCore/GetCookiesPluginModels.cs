using System.Text.Json.Serialization;

namespace GetCookies.AspNetCore;

/// <summary>
/// Paid Mode status, appearance, and cookie declaration state returned by
/// <c>GET /api/v1/plugin/domains/{domainId}/status</c>.
/// </summary>
public sealed record GetCookiesPluginStatus
{
    [JsonPropertyName("domain_id")]
    public string DomainId { get; init; } = string.Empty;

    [JsonPropertyName("domain")]
    public string Domain { get; init; } = string.Empty;

    [JsonPropertyName("authenticated")]
    public bool Authenticated { get; init; }

    [JsonPropertyName("paid_mode")]
    public bool PaidMode { get; init; }

    [JsonPropertyName("plan_tier")]
    public string PlanTier { get; init; } = "free";

    [JsonPropertyName("features")]
    public GetCookiesPluginFeatures Features { get; init; } = new();

    [JsonPropertyName("appearance")]
    public GetCookiesAppearance Appearance { get; init; } = new();

    [JsonPropertyName("valid_positions")]
    public List<string> ValidPositions { get; init; } = new();

    [JsonPropertyName("declaration_summary")]
    public GetCookiesDeclarationSummary DeclarationSummary { get; init; } = new();

    [JsonPropertyName("declaration")]
    public GetCookiesDeclarationDetails? Declaration { get; init; }

    [JsonPropertyName("urls")]
    public GetCookiesPluginUrls Urls { get; init; } = new();
}

public sealed record GetCookiesPluginFeatures
{
    [JsonPropertyName("cookie_declaration")]
    public bool CookieDeclaration { get; init; }

    [JsonPropertyName("cookie_visibility")]
    public bool CookieVisibility { get; init; }

    [JsonPropertyName("style_matcher")]
    public bool StyleMatcher { get; init; }

    [JsonPropertyName("custom_appearance")]
    public bool CustomAppearance { get; init; }

    [JsonPropertyName("remove_branding")]
    public bool RemoveBranding { get; init; }
}

public sealed record GetCookiesAppearance
{
    [JsonPropertyName("theme")]
    public string Theme { get; init; } = "light";

    [JsonPropertyName("layout")]
    public string Layout { get; init; } = "box";

    [JsonPropertyName("position")]
    public string Position { get; init; } = "bottom-left";

    [JsonPropertyName("primary_color")]
    public string PrimaryColor { get; init; } = "#1976d2";

    [JsonPropertyName("accent_color")]
    public string AccentColor { get; init; } = "#1565c0";

    [JsonPropertyName("background_color")]
    public string BackgroundColor { get; init; } = "#ffffff";

    [JsonPropertyName("text_color")]
    public string TextColor { get; init; } = "#111827";

    [JsonPropertyName("button_color")]
    public string ButtonColor { get; init; } = "#1976d2";

    [JsonPropertyName("button_text_color")]
    public string ButtonTextColor { get; init; } = "#ffffff";

    [JsonPropertyName("reject_button_color")]
    public string? RejectButtonColor { get; init; }

    [JsonPropertyName("reject_button_text_color")]
    public string? RejectButtonTextColor { get; init; }

    [JsonPropertyName("border_radius")]
    public int BorderRadius { get; init; } = 8;

    [JsonPropertyName("font_family")]
    public string FontFamily { get; init; } = "system-ui, -apple-system, sans-serif";

    [JsonPropertyName("logo_url")]
    public string? LogoUrl { get; init; }
}

public sealed record GetCookiesAppearanceUpdate
{
    [JsonPropertyName("theme")]
    public string? Theme { get; init; }

    [JsonPropertyName("layout")]
    public string? Layout { get; init; }

    [JsonPropertyName("position")]
    public string? Position { get; init; }

    [JsonPropertyName("primary_color")]
    public string? PrimaryColor { get; init; }

    [JsonPropertyName("accent_color")]
    public string? AccentColor { get; init; }

    [JsonPropertyName("background_color")]
    public string? BackgroundColor { get; init; }

    [JsonPropertyName("text_color")]
    public string? TextColor { get; init; }

    [JsonPropertyName("button_color")]
    public string? ButtonColor { get; init; }

    [JsonPropertyName("button_text_color")]
    public string? ButtonTextColor { get; init; }

    [JsonPropertyName("border_radius")]
    public int? BorderRadius { get; init; }

    [JsonPropertyName("font_family")]
    public string? FontFamily { get; init; }
}

public sealed record GetCookiesDeclarationSummary
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }

    [JsonPropertyName("layout")]
    public string Layout { get; init; } = "accordion";

    [JsonPropertyName("columns")]
    public List<string> Columns { get; init; } = new();

    [JsonPropertyName("show_last_scan_date")]
    public bool ShowLastScanDate { get; init; } = true;

    [JsonPropertyName("total_detected_cookies")]
    public int TotalDetectedCookies { get; init; }

    [JsonPropertyName("visible_cookies_count")]
    public int VisibleCookiesCount { get; init; }

    [JsonPropertyName("hidden_cookies_count")]
    public int HiddenCookiesCount { get; init; }

    [JsonPropertyName("last_scan_at")]
    public string? LastScanAt { get; init; }
}

public sealed record GetCookiesDeclarationDetails
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }

    [JsonPropertyName("layout")]
    public string Layout { get; init; } = "accordion";

    [JsonPropertyName("columns")]
    public List<string> Columns { get; init; } = new();

    [JsonPropertyName("hidden_cookies")]
    public List<string> HiddenCookies { get; init; } = new();

    [JsonPropertyName("show_last_scan_date")]
    public bool ShowLastScanDate { get; init; } = true;

    [JsonPropertyName("custom_intro")]
    public string? CustomIntro { get; init; }

    [JsonPropertyName("total_detected_cookies")]
    public int TotalDetectedCookies { get; init; }

    [JsonPropertyName("visible_cookies_count")]
    public int VisibleCookiesCount { get; init; }

    [JsonPropertyName("hidden_cookies_count")]
    public int HiddenCookiesCount { get; init; }

    [JsonPropertyName("cookies")]
    public List<GetCookiesDetectedCookie> Cookies { get; init; } = new();
}

public sealed record GetCookiesDetectedCookie
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("domain")]
    public string? Domain { get; init; }

    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    [JsonPropertyName("category")]
    public string? Category { get; init; }

    [JsonPropertyName("category_label")]
    public string? CategoryLabel { get; init; }

    [JsonPropertyName("duration")]
    public string? Duration { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("source")]
    public string Source { get; init; } = "scan";

    [JsonPropertyName("visibility_key")]
    public string VisibilityKey { get; init; } = string.Empty;

    [JsonPropertyName("visible")]
    public bool Visible { get; init; } = true;
}

public sealed record GetCookiesPluginUrls
{
    [JsonPropertyName("upgrade")]
    public string Upgrade { get; init; } = string.Empty;

    [JsonPropertyName("dashboard")]
    public string Dashboard { get; init; } = string.Empty;

    [JsonPropertyName("widget_editor")]
    public string WidgetEditor { get; init; } = string.Empty;

    [JsonPropertyName("declaration_editor")]
    public string DeclarationEditor { get; init; } = string.Empty;

    [JsonPropertyName("connect")]
    public string Connect { get; init; } = string.Empty;

    [JsonPropertyName("public_declaration_api")]
    public string PublicDeclarationApi { get; init; } = string.Empty;

    [JsonPropertyName("declaration_embed_js")]
    public string DeclarationEmbedJs { get; init; } = string.Empty;
}

public sealed record GetCookiesMatchStyleResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public string? Error { get; init; }

    [JsonPropertyName("applied")]
    public bool Applied { get; init; }

    [JsonPropertyName("analyzed_url")]
    public string? AnalyzedUrl { get; init; }

    [JsonPropertyName("palette_source")]
    public string PaletteSource { get; init; } = "page";

    [JsonPropertyName("appearance")]
    public GetCookiesAppearance? Appearance { get; init; }
}

public sealed record GetCookiesAppearanceUpdateResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public string? Error { get; init; }

    [JsonPropertyName("updated")]
    public bool Updated { get; init; }

    [JsonPropertyName("appearance")]
    public GetCookiesAppearance? Appearance { get; init; }

    [JsonPropertyName("widget_editor_url")]
    public string? WidgetEditorUrl { get; init; }
}

public sealed record GetCookiesDeclarationSettingsUpdate
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; } = true;

    [JsonPropertyName("layout")]
    public string? Layout { get; init; }

    [JsonPropertyName("columns")]
    public List<string>? Columns { get; init; }

    [JsonPropertyName("hidden_cookies")]
    public List<string>? HiddenCookies { get; init; }

    [JsonPropertyName("show_last_scan_date")]
    public bool? ShowLastScanDate { get; init; }

    [JsonPropertyName("custom_intro")]
    public string? CustomIntro { get; init; }
}

public sealed record GetCookiesDeclarationSettingsResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public string? Error { get; init; }

    [JsonPropertyName("updated")]
    public bool Updated { get; init; }

    [JsonPropertyName("total_detected_cookies")]
    public int TotalDetectedCookies { get; init; }

    [JsonPropertyName("visible_cookies_count")]
    public int VisibleCookiesCount { get; init; }

    [JsonPropertyName("hidden_cookies_count")]
    public int HiddenCookiesCount { get; init; }

    [JsonPropertyName("cookies")]
    public List<GetCookiesDetectedCookie> Cookies { get; init; } = new();
}
