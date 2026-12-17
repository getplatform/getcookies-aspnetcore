using System.Net;
using System.Text;
using GetCookies.AspNetCore.TagHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace GetCookies.AspNetCore.Tests;

public class GetCookiesAdminStudioAndPluginClientTests
{
    private const string SampleDomainId = "1b4e28ba-2fa1-11d2-883f-0016d3cca427";
    private const string SampleToken = "gcpat_aspnetcore_token_42";

    [Fact]
    public async Task PluginClient_Methods_CallExpectedEndpoints_AndInvalidateDeclarationCache()
    {
        var declCalls = 0;
        var handler = new RecordingHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (req.Method == HttpMethod.Get && path.Contains("/public/cookie-declaration/"))
            {
                declCalls++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"<div>decl-{declCalls}</div>", Encoding.UTF8, "text/html")
                };
            }

            if (req.Method == HttpMethod.Get && path.EndsWith("/status"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(@"{
                      ""domain_id"": ""1b4e28ba-2fa1-11d2-883f-0016d3cca427"",
                      ""authenticated"": true,
                      ""paid_mode"": true,
                      ""plan_tier"": ""pro"",
                      ""appearance"": { ""primary_color"": ""#0f766e"", ""border_radius"": 10 },
                      ""declaration_summary"": { ""total_detected_cookies"": 4, ""visible_cookies_count"": 3, ""hidden_cookies_count"": 1 },
                      ""declaration"": { ""layout"": ""table"", ""cookies"": [ { ""name"": ""_ga"", ""visibility_key"": ""_ga|.example.com"", ""visible"": true } ] }
                    }", Encoding.UTF8, "application/json")
                };
            }

            if (req.Method == HttpMethod.Post && path.EndsWith("/match-style"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(@"{""applied"":true,""analyzed_url"":""https://example.com/"",""palette_source"":""page"",""appearance"":{""primary_color"":""#111827""}}", Encoding.UTF8, "application/json")
                };
            }

            if (req.Method == HttpMethod.Patch && path.EndsWith("/appearance"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(@"{""updated"":true,""appearance"":{""layout"":""banner"",""border_radius"":12}}", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(@"{""updated"":true,""total_detected_cookies"":4,""visible_cookies_count"":2,""hidden_cookies_count"":2,""cookies"":[]}", Encoding.UTF8, "application/json")
            };
        });

        var options = Options.Create(new GetCookiesOptions
        {
            DomainId = SampleDomainId,
            PluginToken = SampleToken,
            ApiUrl = "https://api.getcookies.co",
            UseRequestCultureForDeclaration = false
        });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var client = new GetCookiesClient(new HttpClient(handler), options, cache, NullLogger<GetCookiesClient>.Instance);

        var status = await client.GetPluginStatusAsync("en");
        Assert.NotNull(status);
        Assert.True(status!.PaidMode);
        Assert.Equal("pro", status.PlanTier);
        Assert.Equal($"Bearer {SampleToken}", handler.LastAuthorization);
        Assert.Equal(SampleToken, handler.LastApiKey);

        var match = await client.MatchSiteStyleAsync("https://example.com/", true, "page");
        Assert.True(match.Success);
        Assert.True(match.Applied);
        Assert.Equal("#111827", match.Appearance?.PrimaryColor);

        var app = await client.UpdateAppearanceAsync(new GetCookiesAppearanceUpdate { Layout = "banner", BorderRadius = 12 });
        Assert.True(app.Success);
        Assert.Equal("banner", app.Appearance?.Layout);

        // Populate declaration HTML cache
        Assert.Equal("<div>decl-1</div>", await client.GetCookieDeclarationHtmlAsync());
        Assert.Equal("<div>decl-1</div>", await client.GetCookieDeclarationHtmlAsync());
        Assert.Equal(1, declCalls);

        // Update declaration settings -> invalidates IMemoryCache
        var decl = await client.UpdateDeclarationSettingsAsync(new GetCookiesDeclarationSettingsUpdate
        {
            Enabled = true,
            Layout = "table",
            HiddenCookies = new List<string> { "_fbp|.example.com" }
        });
        Assert.True(decl.Success);
        Assert.Equal(2, decl.VisibleCookiesCount);

        Assert.Equal("<div>decl-2</div>", await client.GetCookieDeclarationHtmlAsync());
        Assert.Equal(2, declCalls);
    }

    [Fact]
    public async Task AdminStudioTagHelper_RendersPaidModeControls_WithCspNonce()
    {
        var client = Substitute.For<IGetCookiesClient>();
        client.GetPluginStatusAsync("en", Arg.Any<CancellationToken>())
            .Returns(new GetCookiesPluginStatus
            {
                DomainId = SampleDomainId,
                PaidMode = true,
                PlanTier = "starter",
                Authenticated = true,
                Appearance = new GetCookiesAppearance { PrimaryColor = "#2563eb", BorderRadius = 10 },
                Declaration = new GetCookiesDeclarationDetails
                {
                    Layout = "table",
                    Cookies = new List<GetCookiesDetectedCookie>
                    {
                        new GetCookiesDetectedCookie { Name = "_ga", Domain = ".example.com", CategoryLabel = "Analytics", VisibilityKey = "_ga|.example.com", Visible = true },
                        new GetCookiesDetectedCookie { Name = "_fbp", Domain = ".example.com", CategoryLabel = "Marketing", VisibilityKey = "_fbp|.example.com", Visible = false }
                    }
                }
            });

        var options = Options.Create(new GetCookiesOptions
        {
            DomainId = SampleDomainId,
            PluginToken = SampleToken,
            UseRequestCultureForDeclaration = false
        });
        var httpContext = new DefaultHttpContext();
        httpContext.Items["CspNonce"] = "studio-nonce";

        var tagHelper = new GetCookiesAdminStudioTagHelper(client, options, new HttpContextAccessor { HttpContext = httpContext });
        var ctx = new TagHelperContext("getcookies-admin-studio", new TagHelperAttributeList(), new Dictionary<object, object>(), "s1");
        var outp = new TagHelperOutput("getcookies-admin-studio", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await tagHelper.ProcessAsync(ctx, outp);

        var html = outp.Content.GetContent();
        Assert.Contains("data-paid-mode=\"true\"", html);
        Assert.Contains("Paid Mode Active (starter)", html);
        Assert.Contains("Always-Updated Legal Cookie List on Your Cookie Page", html);
        Assert.Contains("Match My Site's Design", html);
        Assert.Contains("Showing 1 of 2 detected cookies", html);
        Assert.Contains("nonce=\"studio-nonce\"", html);
        Assert.Contains("tabular-nums", html);
    }

    [Fact]
    public async Task AdminStudioTagHelper_RendersFreePreviewMode_WithUpgradeCta()
    {
        var client = Substitute.For<IGetCookiesClient>();
        client.GetPluginStatusAsync("en", Arg.Any<CancellationToken>())
            .Returns(new GetCookiesPluginStatus
            {
                DomainId = SampleDomainId,
                PaidMode = false,
                PlanTier = "free",
                Urls = new GetCookiesPluginUrls { Upgrade = $"https://getcookies.co/billing?domain={SampleDomainId}" }
            });

        var options = Options.Create(new GetCookiesOptions { DomainId = SampleDomainId, UseRequestCultureForDeclaration = false });
        var tagHelper = new GetCookiesAdminStudioTagHelper(client, options, new HttpContextAccessor());
        var ctx = new TagHelperContext("getcookies-admin-studio", new TagHelperAttributeList(), new Dictionary<object, object>(), "s2");
        var outp = new TagHelperOutput("getcookies-admin-studio", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await tagHelper.ProcessAsync(ctx, outp);

        var html = outp.Content.GetContent();
        Assert.Contains("data-paid-mode=\"false\"", html);
        Assert.Contains("Paid Mode Preview (Starter+)", html);
        Assert.Contains("Activate Paid Mode on GetCookies.co", html);
        Assert.Contains($"https://getcookies.co/billing?domain={SampleDomainId}", html);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public string? LastAuthorization { get; private set; }
        public string? LastApiKey { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastApiKey = request.Headers.TryGetValues("X-API-Key", out var v) ? v.FirstOrDefault() : null;
            return Task.FromResult(_responder(request));
        }
    }
}
