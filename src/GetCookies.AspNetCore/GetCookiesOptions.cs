namespace GetCookies.AspNetCore;

/// <summary>
/// Configuration options for GetCookies ASP.NET Core and Blazor integration.
/// Bound from the <c>GetCookies</c> configuration section by default.
/// </summary>
public sealed class GetCookiesOptions
{
    /// <summary>Gets or sets the domain UUID from the GetCookies dashboard.</summary>
    public string DomainId { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional GetCookies API key.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a GetCookies Plugin API token (<c>gcpat_...</c> or <c>olc_...</c>).
    /// When set, takes precedence over <see cref="ApiKey"/> on plugin management calls.
    /// </summary>
    public string PluginToken { get; set; } = string.Empty;

    internal string ResolveApiToken()
        => !string.IsNullOrWhiteSpace(PluginToken) ? PluginToken.Trim() : ApiKey.Trim();

    /// <summary>Gets or sets the GetCookies API base URL.</summary>
    public string ApiUrl { get; set; } = "https://api.getcookies.co";

    /// <summary>Gets or sets the synchronous GetCookies widget loader URL.</summary>
    public string LoaderUrl { get; set; } = "https://api.getcookies.co/api/v1/widget/loader.js";

    /// <summary>Gets or sets the client-side Cookie Declaration embed script URL.</summary>
    public string DeclarationScriptUrl { get; set; } = "https://api.getcookies.co/api/v1/widget/cookie-declaration.js";

    /// <summary>Gets or sets whether automatic third-party tracker blocking is enabled.</summary>
    public bool EnableAutoBlocking { get; set; } = true;

    /// <summary>Gets or sets whether Microsoft UET Consent Mode signals are enabled.</summary>
    public bool EnableUetConsentMode { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the GetCookies loader script is automatically prepended to every Razor
    /// <c>&lt;head&gt;</c> tag via <see cref="Microsoft.AspNetCore.Razor.TagHelpers.ITagHelperComponent"/>.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool AutoInjectHeadScript { get; set; } = true;

    /// <summary>
    /// Gets or sets path prefixes where automatic <c>&lt;head&gt;</c> script injection is skipped
    /// (for example <c>/admin</c>, <c>/swagger</c>, <c>/health</c>).
    /// </summary>
    public List<string> ExcludedPathPrefixes { get; set; } = new() { "/swagger", "/_framework", "/_blazor" };

    /// <summary>Gets or sets whether <c>CultureInfo.CurrentUICulture</c> is used when no explicit language is passed to the declaration.</summary>
    public bool UseRequestCultureForDeclaration { get; set; } = true;

    /// <summary>Gets or sets the fallback ISO 639-1 language code for the cookie declaration.</summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>Gets or sets the default cookie declaration layout (<c>accordion</c>, <c>table</c>, <c>cards</c>, or <c>flat</c>).</summary>
    public string DeclarationLayout { get; set; } = "accordion";

    /// <summary>Gets or sets the comma-separated columns shown in the cookie declaration.</summary>
    public string DeclarationColumns { get; set; } = "name,provider,duration,description";

    /// <summary>Gets or sets the default declaration rendering mode (<c>server</c> or <c>embed</c>).</summary>
    public string DeclarationMode { get; set; } = "server";

    /// <summary>Gets or sets whether scoped CSS styles are included in server-rendered cookie declarations.</summary>
    public bool DeclarationIncludeStyles { get; set; } = true;

    /// <summary>Gets or sets how long server-fetched cookie declarations are cached in memory (in minutes).</summary>
    public int DeclarationCacheMinutes { get; set; } = 30;

    /// <summary>Gets or sets whether a CSP script nonce from <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/> is attached to rendered script tags.</summary>
    public bool EnableCspNonce { get; set; } = true;

    /// <summary>Gets or sets the primary <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/> key containing the per-request CSP nonce.</summary>
    public string CspNonceHttpContextItemKey { get; set; } = "CspNonce";
}
