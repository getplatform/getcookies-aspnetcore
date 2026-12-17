using System.Globalization;
using System.Net;
using System.Text;
using GetCookies.AspNetCore.TagHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GetCookies.AspNetCore.Tests;

public class GetCookiesAspNetCoreTests
{
    private const string SampleDomainId = "1b4e28ba-2fa1-11d2-883f-0016d3cca427";

    [Fact]
    public void HeadScriptBuilder_Emits_Synchronous_OptimizerSafe_Loader_Tag()
    {
        var opts = new GetCookiesOptions { DomainId = SampleDomainId };
        var html = HeadScriptBuilder.Build(opts, preview: true, cspNonce: "nonce-123");

        Assert.Contains($"https://api.getcookies.co/api/v1/widget/loader.js?id={SampleDomainId}", html);
        Assert.Contains("data-platform=\"aspnetcore\"", html);
        Assert.Contains("data-cfasync=\"false\"", html);
        Assert.Contains("data-no-optimize=\"1\"", html);
        Assert.Contains("data-no-defer=\"1\"", html);
        Assert.Contains("data-preview=\"true\"", html);
        Assert.Contains("nonce=\"nonce-123\"", html);
        Assert.DoesNotContain("async", html.Replace("data-cfasync", ""));
        Assert.DoesNotContain(" defer", html);
    }

    [Fact]
    public void HeadScriptBuilder_Respects_AutoBlocking_Uet_And_BlankDomain()
    {
        var blank = HeadScriptBuilder.Build(new GetCookiesOptions());
        Assert.Equal("<!-- GetCookies.AspNetCore: DomainId not configured -->", blank);

        var disabled = HeadScriptBuilder.Build(new GetCookiesOptions
        {
            DomainId = SampleDomainId,
            EnableAutoBlocking = false,
            EnableUetConsentMode = false
        });
        Assert.Contains("data-blocking=\"off\"", disabled);
        Assert.Contains("data-uet=\"off\"", disabled);
    }

    [Fact]
    public void ResolveLanguage_Normalizes_Norwegian_Bokmal_And_Nynorsk_To_No()
    {
        var opts = new GetCookiesOptions { DefaultLanguage = "en", UseRequestCultureForDeclaration = true };
        var prev = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("nb-NO");
            Assert.Equal("no", HeadScriptBuilder.ResolveLanguage(null, opts));

            CultureInfo.CurrentUICulture = new CultureInfo("nn-NO");
            Assert.Equal("no", HeadScriptBuilder.ResolveLanguage(null, opts));

            Assert.Equal("de", HeadScriptBuilder.ResolveLanguage("de-DE", opts));
        }
        finally
        {
            CultureInfo.CurrentUICulture = prev;
        }
    }

    [Fact]
    public void IsExcludedRequest_Matches_Path_Segments_Only()
    {
        var opts = new GetCookiesOptions { ExcludedPathPrefixes = new List<string> { "/swagger", "/admin" } };

        var swaggerCtx = new DefaultHttpContext();
        swaggerCtx.Request.Path = "/swagger/index.html";
        Assert.True(HeadScriptBuilder.IsExcludedRequest(swaggerCtx, opts));

        var normalCtx = new DefaultHttpContext();
        normalCtx.Request.Path = "/admin-guide";
        Assert.False(HeadScriptBuilder.IsExcludedRequest(normalCtx, opts));
    }

    [Fact]
    public void HeadTagHelperComponent_Prepends_Once_And_Deduplicates()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items["CspNonce"] = "abc999";
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var opts = Options.Create(new GetCookiesOptions { DomainId = SampleDomainId, AutoInjectHeadScript = true });

        var component = new GetCookiesHeadTagHelperComponent(opts, accessor);
        var ctx = new TagHelperContext("head", new TagHelperAttributeList(), new Dictionary<object, object>(), "id1");
        var output = new TagHelperOutput("head", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        component.Process(ctx, output);
        var first = output.PreContent.GetContent();
        Assert.Contains("nonce=\"abc999\"", first);

        var secondOutput = new TagHelperOutput("head", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        component.Process(ctx, secondOutput);
        Assert.Equal(string.Empty, secondOutput.PreContent.GetContent());
    }

    [Fact]
    public async Task Client_Fetches_Html_Declaration_Caches_And_Handles_403_PaidPlan_Gate()
    {
        var calls = 0;
        Uri? requestedUri = null;
        var handler = new StubHttpHandler(req =>
        {
            calls++;
            requestedUri = req.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<div class=\"gc-decl\" data-layout=\"table\">OK</div>", Encoding.UTF8, "text/html")
            };
        });

        var options = Options.Create(new GetCookiesOptions
        {
            DomainId = SampleDomainId,
            DeclarationLayout = "table",
            UseRequestCultureForDeclaration = false,
            DefaultLanguage = "no"
        });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var client = new GetCookiesClient(new HttpClient(handler), options, cache, NullLogger<GetCookiesClient>.Instance);

        var html1 = await client.GetCookieDeclarationHtmlAsync();
        var html2 = await client.GetCookieDeclarationHtmlAsync();

        Assert.Equal(1, calls);
        Assert.Equal("<div class=\"gc-decl\" data-layout=\"table\">OK</div>", html1);
        Assert.Equal(html1, html2);
        Assert.NotNull(requestedUri);
        Assert.Contains($"/api/v1/public/cookie-declaration/domains/{SampleDomainId}", requestedUri!.AbsolutePath);
        Assert.Contains("format=html", requestedUri.Query);
        Assert.Contains("language=no", requestedUri.Query);
        Assert.Contains("layout=table", requestedUri.Query);

        // Free-plan 403 -> TagHelper emits clean comment without throwing
        var freeHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var cache2 = new MemoryCache(new MemoryCacheOptions());
        var freeClient = new GetCookiesClient(new HttpClient(freeHandler), options, cache2, NullLogger<GetCookiesClient>.Instance);
        var tagHelper = new GetCookiesDeclarationTagHelper(freeClient, options, new HttpContextAccessor());

        var thCtx = new TagHelperContext("getcookies-declaration", new TagHelperAttributeList(), new Dictionary<object, object>(), "id2");
        var thOut = new TagHelperOutput("getcookies-declaration", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await tagHelper.ProcessAsync(thCtx, thOut);

        Assert.Contains("requires a paid GetCookies plan", thOut.Content.GetContent());
    }

    [Fact]
    public async Task DeclarationTagHelper_EmbedMode_Renders_Widget_Div_And_Script()
    {
        var options = Options.Create(new GetCookiesOptions
        {
            DomainId = SampleDomainId,
            UseRequestCultureForDeclaration = false,
            DefaultLanguage = "en"
        });
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var client = new GetCookiesClient(new HttpClient(handler), options, cache, NullLogger<GetCookiesClient>.Instance);

        var httpContext = new DefaultHttpContext();
        httpContext.Items["CspNonce"] = "embed-nonce";
        var tagHelper = new GetCookiesDeclarationTagHelper(client, options, new HttpContextAccessor { HttpContext = httpContext })
        {
            Mode = "embed",
            Layout = "cards",
            Language = "sv"
        };

        var thCtx = new TagHelperContext("getcookies-declaration", new TagHelperAttributeList(), new Dictionary<object, object>(), "id3");
        var thOut = new TagHelperOutput("getcookies-declaration", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await tagHelper.ProcessAsync(thCtx, thOut);

        var rendered = thOut.Content.GetContent();
        Assert.Contains($"data-domain-id=\"{SampleDomainId}\"", rendered);
        Assert.Contains("data-layout=\"cards\"", rendered);
        Assert.Contains("data-language=\"sv\"", rendered);
        Assert.Contains("cookie-declaration.js", rendered);
        Assert.Contains("nonce=\"embed-nonce\"", rendered);
    }

    [Fact]
    public async Task Middleware_Detects_Gpc_Header_And_AddGetCookies_Is_Idempotent()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GetCookies:DomainId"] = SampleDomainId
            })
            .Build();

        var services = new ServiceCollection();
        services.AddGetCookies(config);
        services.AddGetCookies(config);

        using var provider = services.BuildServiceProvider();
        var resolved = provider.GetRequiredService<IOptions<GetCookiesOptions>>().Value;
        Assert.Equal(SampleDomainId, resolved.DomainId);

        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["Sec-GPC"] = "1";
        var mw = new GetCookiesMiddleware(_ => Task.CompletedTask);
        await mw.InvokeAsync(ctx);
        Assert.Equal(true, ctx.Items[HeadScriptBuilder.GpcDetectedItemKey]);
    }

    private sealed class StubHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_responder(request));
    }
}
