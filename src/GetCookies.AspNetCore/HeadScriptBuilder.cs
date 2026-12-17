using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Http;

namespace GetCookies.AspNetCore;

/// <summary>
/// Builds optimizer-safe synchronous <c>&lt;head&gt;</c> loader tags and declaration embed snippets,
/// and resolves request culture, CSP nonces, and path exclusions.
/// </summary>
public static class HeadScriptBuilder
{
    public const string HeadRenderedItemKey = "GetCookies.AspNetCore.HeadRendered";
    public const string GpcDetectedItemKey = "GetCookies.AspNetCore.GpcDetected";

    private static readonly string[] FallbackNonceKeys = { "CspNonce", "csp-nonce", "ScriptNonce" };

    public static string Build(GetCookiesOptions options, bool preview = false, string? cspNonce = null)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.DomainId))
        {
            return "<!-- GetCookies.AspNetCore: DomainId not configured -->";
        }

        var loaderUrl = string.IsNullOrWhiteSpace(options.LoaderUrl)
            ? "https://api.getcookies.co/api/v1/widget/loader.js"
            : options.LoaderUrl.Trim();
        var separator = loaderUrl.Contains('?') ? '&' : '?';
        var src = $"{loaderUrl}{separator}id={Uri.EscapeDataString(options.DomainId.Trim())}";

        var blocking = options.EnableAutoBlocking ? string.Empty : " data-blocking=\"off\"";
        var uet = options.EnableUetConsentMode ? string.Empty : " data-uet=\"off\"";
        var previewAttr = preview ? " data-preview=\"true\"" : string.Empty;
        var nonceAttr = !string.IsNullOrWhiteSpace(cspNonce)
            ? $" nonce=\"{EscapeHtml(cspNonce!.Trim())}\""
            : string.Empty;

        // Synchronous on purpose (never async or defer) so Google Consent Mode v2 and UET defaults run first.
        return $"<script src=\"{EscapeHtml(src)}\" data-platform=\"aspnetcore\" data-cfasync=\"false\" data-no-optimize=\"1\" data-no-defer=\"1\"{blocking}{uet}{previewAttr}{nonceAttr}></script>{Environment.NewLine}";
    }

    public static string BuildDeclarationEmbed(
        GetCookiesOptions options,
        string? language = null,
        string? layout = null,
        string? columns = null,
        string? cspNonce = null)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.DomainId))
        {
            return "<!-- GetCookies.AspNetCore: DomainId not configured -->";
        }

        var effectiveLang = ResolveLanguage(language, options);
        var effectiveLayout = string.IsNullOrWhiteSpace(layout) ? options.DeclarationLayout : layout!.Trim();
        var effectiveCols = string.IsNullOrWhiteSpace(columns) ? options.DeclarationColumns : columns!.Trim();
        var scriptUrl = string.IsNullOrWhiteSpace(options.DeclarationScriptUrl)
            ? "https://api.getcookies.co/api/v1/widget/cookie-declaration.js"
            : options.DeclarationScriptUrl.Trim();
        var apiBase = string.IsNullOrWhiteSpace(options.ApiUrl)
            ? "https://api.getcookies.co"
            : options.ApiUrl.Trim().TrimEnd('/');

        var nonceAttr = !string.IsNullOrWhiteSpace(cspNonce)
            ? $" nonce=\"{EscapeHtml(cspNonce!.Trim())}\""
            : string.Empty;

        return string.Concat(
            "<div id=\"getcookies-declaration\" data-getcookies-declaration",
            " data-domain-id=\"", EscapeHtml(options.DomainId.Trim()), "\"",
            " data-language=\"", EscapeHtml(effectiveLang), "\"",
            " data-layout=\"", EscapeHtml(effectiveLayout), "\"",
            " data-columns=\"", EscapeHtml(effectiveCols), "\"",
            " data-api-base=\"", EscapeHtml(apiBase), "\"></div>",
            "<script src=\"", EscapeHtml(scriptUrl), "\" async", nonceAttr, "></script>");
    }

    public static bool IsExcludedRequest(HttpContext? context, GetCookiesOptions options)
    {
        if (context is null || options.ExcludedPathPrefixes.Count == 0)
        {
            return false;
        }

        var path = context.Request.Path.Value;
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (var rawPrefix in options.ExcludedPathPrefixes)
        {
            if (string.IsNullOrWhiteSpace(rawPrefix))
            {
                continue;
            }

            var prefix = rawPrefix.Trim().TrimEnd('/');
            if (prefix.Length == 0)
            {
                continue;
            }

            if (path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsPreviewRequest(HttpContext? context)
        => string.Equals(context?.Request.Query["getcookies_preview"].ToString(), "1", StringComparison.Ordinal);

    public static string? ResolveCspNonce(HttpContext? context, GetCookiesOptions options)
    {
        if (!options.EnableCspNonce || context is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(options.CspNonceHttpContextItemKey) &&
            context.Items.TryGetValue(options.CspNonceHttpContextItemKey, out var val) &&
            val is string primary &&
            !string.IsNullOrWhiteSpace(primary))
        {
            return primary;
        }

        foreach (var key in FallbackNonceKeys)
        {
            if (context.Items.TryGetValue(key, out var fallbackVal) &&
                fallbackVal is string s &&
                !string.IsNullOrWhiteSpace(s))
            {
                return s;
            }
        }

        return null;
    }

    public static string ResolveLanguage(string? explicitLanguage, GetCookiesOptions options)
    {
        string candidate;
        if (!string.IsNullOrWhiteSpace(explicitLanguage))
        {
            candidate = explicitLanguage!.Trim();
        }
        else if (options.UseRequestCultureForDeclaration)
        {
            var twoLetter = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            candidate = !string.IsNullOrWhiteSpace(twoLetter) && !string.Equals(twoLetter, "iv", StringComparison.OrdinalIgnoreCase)
                ? twoLetter
                : options.DefaultLanguage;
        }
        else
        {
            candidate = options.DefaultLanguage;
        }

        if (string.IsNullOrWhiteSpace(candidate))
        {
            return "en";
        }

        var dashIdx = candidate.IndexOf('-');
        if (dashIdx > 0)
        {
            candidate = candidate.Substring(0, dashIdx);
        }

        var lower = candidate.ToLowerInvariant();
        return lower is "nb" or "nn" ? "no" : lower;
    }

    public static bool DetectGpcSignal(HttpContext? context)
    {
        if (context is null)
        {
            return false;
        }

        var gpc = context.Request.Headers["Sec-GPC"].ToString();
        if (string.Equals(gpc, "1", StringComparison.Ordinal))
        {
            return true;
        }

        var dnt = context.Request.Headers["DNT"].ToString();
        return string.Equals(dnt, "1", StringComparison.Ordinal);
    }

    internal static string EscapeHtml(string value) => WebUtility.HtmlEncode(value);
}
