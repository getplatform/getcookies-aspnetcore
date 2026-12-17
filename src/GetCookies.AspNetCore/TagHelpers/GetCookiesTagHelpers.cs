using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.AspNetCore.TagHelpers;

/// <summary>
/// Renders the synchronous GetCookies loader tag inside <c>&lt;head&gt;</c>.
/// Usage: <c>&lt;getcookies-head /&gt;</c>
/// </summary>
[HtmlTargetElement("getcookies-head", TagStructure = TagStructure.WithoutEndTag)]
public sealed class GetCookiesHeadTagHelper : TagHelper
{
    private readonly IOptions<GetCookiesOptions> _options;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GetCookiesHeadTagHelper(
        IOptions<GetCookiesOptions> options,
        IHttpContextAccessor httpContextAccessor)
    {
        _options = options;
        _httpContextAccessor = httpContextAccessor;
    }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is not null)
        {
            if (httpContext.Items.ContainsKey(HeadScriptBuilder.HeadRenderedItemKey))
            {
                output.SuppressOutput();
                return;
            }
            httpContext.Items[HeadScriptBuilder.HeadRenderedItemKey] = true;
        }

        var options = _options.Value;
        var preview = HeadScriptBuilder.IsPreviewRequest(httpContext);
        var nonce = HeadScriptBuilder.ResolveCspNonce(httpContext, options);
        output.Content.SetHtmlContent(HeadScriptBuilder.Build(options, preview, nonce));
    }
}

/// <summary>
/// Renders the live GetCookies Cookie Declaration (paid Starter+ feature) either server-side via REST API
/// (<c>mode="server"</c>, default) or via client-side embed (<c>mode="embed"</c>).
/// Usage: <c>&lt;getcookies-declaration language="no" layout="accordion" /&gt;</c>
/// </summary>
[HtmlTargetElement("getcookies-declaration", TagStructure = TagStructure.WithoutEndTag)]
public sealed class GetCookiesDeclarationTagHelper : TagHelper
{
    private readonly IGetCookiesClient _client;
    private readonly IOptions<GetCookiesOptions> _options;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GetCookiesDeclarationTagHelper(
        IGetCookiesClient client,
        IOptions<GetCookiesOptions> options,
        IHttpContextAccessor httpContextAccessor)
    {
        _client = client;
        _options = options;
        _httpContextAccessor = httpContextAccessor;
    }

    [HtmlAttributeName("language")]
    public string? Language { get; set; }

    [HtmlAttributeName("layout")]
    public string? Layout { get; set; }

    [HtmlAttributeName("columns")]
    public string? Columns { get; set; }

    [HtmlAttributeName("mode")]
    public string? Mode { get; set; }

    [HtmlAttributeName("include-styles")]
    public bool? IncludeStyles { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;
        var options = _options.Value;
        var mode = string.IsNullOrWhiteSpace(Mode) ? options.DeclarationMode : Mode!.Trim();

        if (string.Equals(mode, "embed", StringComparison.OrdinalIgnoreCase))
        {
            var nonce = HeadScriptBuilder.ResolveCspNonce(_httpContextAccessor.HttpContext, options);
            output.Content.SetHtmlContent(
                HeadScriptBuilder.BuildDeclarationEmbed(options, Language, Layout, Columns, nonce));
            return;
        }

        var html = await _client.GetCookieDeclarationHtmlAsync(
            Language,
            Layout,
            Columns,
            IncludeStyles);

        if (string.IsNullOrEmpty(html))
        {
            output.Content.SetHtmlContent(
                "<!-- GetCookies.AspNetCore: Live Cookie Declaration requires a paid GetCookies plan (https://getcookies.co/pricing) -->");
            return;
        }

        output.Content.SetHtmlContent(html);
    }
}

/// <summary>
/// Renders an accessible button that re-opens the GetCookies consent preferences dialog (GDPR Art. 7(3)).
/// Usage: <c>&lt;getcookies-preferences-button label="Cookie settings" class="footer-link" /&gt;</c>
/// </summary>
[HtmlTargetElement("getcookies-preferences-button", TagStructure = TagStructure.WithoutEndTag)]
public sealed class GetCookiesPreferencesButtonTagHelper : TagHelper
{
    [HtmlAttributeName("label")]
    public string Label { get; set; } = "Cookie settings";

    [HtmlAttributeName("class")]
    public string? CssClass { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "button";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("type", "button");
        output.Attributes.SetAttribute("data-getcookies-preferences", "true");
        output.Attributes.SetAttribute(
            "onclick",
            "window.GetCookies&&window.GetCookies.openPreferences&&window.GetCookies.openPreferences()");
        if (!string.IsNullOrWhiteSpace(CssClass))
        {
            output.Attributes.SetAttribute("class", CssClass);
        }
        output.Content.SetContent(Label);
    }
}
