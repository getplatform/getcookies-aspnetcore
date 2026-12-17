using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.AspNetCore;

/// <summary>
/// Automatically prepends the synchronous GetCookies loader script as the first element in <c>&lt;head&gt;</c>
/// when <see cref="GetCookiesOptions.AutoInjectHeadScript"/> is enabled.
/// </summary>
public sealed class GetCookiesHeadTagHelperComponent : TagHelperComponent
{
    private readonly IOptions<GetCookiesOptions> _options;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public GetCookiesHeadTagHelperComponent(
        IOptions<GetCookiesOptions> options,
        IHttpContextAccessor httpContextAccessor)
    {
        _options = options;
        _httpContextAccessor = httpContextAccessor;
    }

    public override int Order => int.MinValue;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!string.Equals(context.TagName, "head", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var options = _options.Value;
        if (!options.AutoInjectHeadScript)
        {
            return;
        }

        var httpContext = _httpContextAccessor.HttpContext;
        if (HeadScriptBuilder.IsExcludedRequest(httpContext, options))
        {
            return;
        }

        if (httpContext is not null)
        {
            if (httpContext.Items.ContainsKey(HeadScriptBuilder.HeadRenderedItemKey))
            {
                return;
            }
            httpContext.Items[HeadScriptBuilder.HeadRenderedItemKey] = true;
        }

        var preview = HeadScriptBuilder.IsPreviewRequest(httpContext);
        var nonce = HeadScriptBuilder.ResolveCspNonce(httpContext, options);
        output.PreContent.AppendHtml(HeadScriptBuilder.Build(options, preview, nonce));
    }
}

/// <summary>
/// Optional middleware that detects Global Privacy Control (<c>Sec-GPC: 1</c> / <c>DNT: 1</c>) on incoming requests.
/// </summary>
public sealed class GetCookiesMiddleware
{
    private readonly RequestDelegate _next;

    public GetCookiesMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Items[HeadScriptBuilder.GpcDetectedItemKey] = HeadScriptBuilder.DetectGpcSignal(context);
        return _next(context);
    }
}
