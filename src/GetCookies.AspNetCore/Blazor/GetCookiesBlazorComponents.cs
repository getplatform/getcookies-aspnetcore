using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GetCookies.AspNetCore.Blazor;

/// <summary>
/// Blazor component for rendering the synchronous GetCookies loader tag inside <c>&lt;HeadContent&gt;</c>
/// or <c>App.razor</c> <c>&lt;head&gt;</c>.
/// </summary>
public sealed class GetCookiesHead : ComponentBase
{
    [Inject]
    private IOptions<GetCookiesOptions> Options { get; set; } = default!;

    [Inject]
    private IHttpContextAccessor? HttpContextAccessor { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var opts = Options.Value;
        var ctx = HttpContextAccessor?.HttpContext;
        var preview = HeadScriptBuilder.IsPreviewRequest(ctx);
        var nonce = HeadScriptBuilder.ResolveCspNonce(ctx, opts);
        builder.AddMarkupContent(0, HeadScriptBuilder.Build(opts, preview, nonce));
    }
}

/// <summary>
/// Blazor component for rendering the live GetCookies Cookie Declaration (paid Starter+ feature).
/// </summary>
public sealed class GetCookiesDeclaration : ComponentBase
{
    private string _markup = string.Empty;

    [Inject]
    private IGetCookiesClient Client { get; set; } = default!;

    [Inject]
    private IOptions<GetCookiesOptions> Options { get; set; } = default!;

    [Parameter]
    public string? Language { get; set; }

    [Parameter]
    public string? Layout { get; set; }

    [Parameter]
    public string? Columns { get; set; }

    [Parameter]
    public string? Mode { get; set; }

    [Parameter]
    public bool? IncludeStyles { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        var opts = Options.Value;
        var effectiveMode = string.IsNullOrWhiteSpace(Mode) ? opts.DeclarationMode : Mode!.Trim();
        if (string.Equals(effectiveMode, "embed", StringComparison.OrdinalIgnoreCase))
        {
            _markup = HeadScriptBuilder.BuildDeclarationEmbed(opts, Language, Layout, Columns);
            return;
        }

        _markup = await Client.GetCookieDeclarationHtmlAsync(Language, Layout, Columns, IncludeStyles)
            ?? "<!-- GetCookies.AspNetCore: Live Cookie Declaration requires a paid GetCookies plan (https://getcookies.co/pricing) -->";
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddMarkupContent(0, _markup);
    }
}
