using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace GetCookies.AspNetCore;

/// <summary>
/// Client for retrieving live cookie declarations and managing Paid Mode plugin settings
/// via the GetCookies API.
/// </summary>
public interface IGetCookiesClient
{
    Task<string?> GetCookieDeclarationHtmlAsync(
        string? language = null,
        string? layout = null,
        string? columns = null,
        bool? includeStyles = null,
        CancellationToken cancellationToken = default);

    Task<CookieDeclaration?> GetCookieDeclarationAsync(
        string? language = null,
        CancellationToken cancellationToken = default);

    Task<GetCookiesPluginStatus?> GetPluginStatusAsync(
        string? language = null,
        CancellationToken cancellationToken = default);

    Task<GetCookiesMatchStyleResult> MatchSiteStyleAsync(
        string? siteUrl = null,
        bool apply = true,
        string paletteSource = "page",
        CancellationToken cancellationToken = default);

    Task<GetCookiesAppearanceUpdateResult> UpdateAppearanceAsync(
        GetCookiesAppearanceUpdate request,
        CancellationToken cancellationToken = default);

    Task<GetCookiesDeclarationSettingsResult> UpdateDeclarationSettingsAsync(
        GetCookiesDeclarationSettingsUpdate request,
        CancellationToken cancellationToken = default);
}

public sealed class GetCookiesClient : IGetCookiesClient
{
    private readonly HttpClient _httpClient;
    private readonly GetCookiesOptions _options;
    private readonly IMemoryCache _cache;
    private readonly ILogger<GetCookiesClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _cacheTokens = new(StringComparer.OrdinalIgnoreCase);

    public GetCookiesClient(
        HttpClient httpClient,
        IOptions<GetCookiesOptions> options,
        IMemoryCache cache,
        ILogger<GetCookiesClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _cache = cache;
        _logger = logger;

        var baseUrl = string.IsNullOrWhiteSpace(_options.ApiUrl)
            ? "https://api.getcookies.co"
            : _options.ApiUrl.Trim();
        _httpClient.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");

        var startupToken = _options.ResolveApiToken();
        if (!string.IsNullOrWhiteSpace(startupToken))
        {
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("X-API-Key", startupToken);
        }

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = SnakeCaseNamingPolicy.Instance,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task<string?> GetCookieDeclarationHtmlAsync(
        string? language = null,
        string? layout = null,
        string? columns = null,
        bool? includeStyles = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            _logger.LogWarning("GetCookies.AspNetCore: DomainId is not configured.");
            return null;
        }

        var domainId = _options.DomainId.Trim();
        var lang = HeadScriptBuilder.ResolveLanguage(language, _options);
        var effectiveLayout = string.IsNullOrWhiteSpace(layout) ? _options.DeclarationLayout : layout!.Trim();
        var effectiveCols = string.IsNullOrWhiteSpace(columns) ? _options.DeclarationColumns : columns!.Trim();
        var styles = includeStyles ?? _options.DeclarationIncludeStyles;

        var cacheKey = $"gc_aspnetcore_decl_html_{domainId}_{lang}_{effectiveLayout}_{effectiveCols}_{styles}";
        if (_options.DeclarationCacheMinutes > 0 &&
            _cache.TryGetValue(cacheKey, out string? cachedHtml) &&
            cachedHtml is not null)
        {
            return cachedHtml;
        }

        try
        {
            var query = new List<string>
            {
                "format=html",
                $"language={Uri.EscapeDataString(lang)}",
                $"include_styles={(styles ? "true" : "false")}"
            };
            if (!string.IsNullOrWhiteSpace(effectiveLayout))
            {
                query.Add($"layout={Uri.EscapeDataString(effectiveLayout)}");
            }
            if (!string.IsNullOrWhiteSpace(effectiveCols))
            {
                query.Add($"columns={Uri.EscapeDataString(effectiveCols)}");
            }

            var url = $"api/v1/public/cookie-declaration/domains/{Uri.EscapeDataString(domainId)}?{string.Join("&", query)}";
            using var response = await _httpClient.GetAsync(url, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogWarning(
                    "GetCookies.AspNetCore: Live Cookie Declaration requires a paid GetCookies plan (Starter+). DomainId={DomainId}",
                    domainId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "GetCookies.AspNetCore: Failed to fetch HTML cookie declaration. Status={StatusCode}",
                    response.StatusCode);
                return null;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            if (_options.DeclarationCacheMinutes > 0 && !string.IsNullOrEmpty(html))
            {
                SetCachedDeclaration(cacheKey, domainId, html);
            }

            return html;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error fetching HTML cookie declaration.");
            return null;
        }
    }

    public async Task<CookieDeclaration?> GetCookieDeclarationAsync(
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            _logger.LogWarning("GetCookies.AspNetCore: DomainId is not configured.");
            return null;
        }

        var domainId = _options.DomainId.Trim();
        var lang = HeadScriptBuilder.ResolveLanguage(language, _options);
        var cacheKey = $"gc_aspnetcore_decl_json_{domainId}_{lang}";

        if (_options.DeclarationCacheMinutes > 0 &&
            _cache.TryGetValue(cacheKey, out CookieDeclaration? cached) &&
            cached is not null)
        {
            return cached;
        }

        try
        {
            var url = $"api/v1/public/cookie-declaration/domains/{Uri.EscapeDataString(domainId)}?language={Uri.EscapeDataString(lang)}";
            using var response = await _httpClient.GetAsync(url, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogWarning(
                    "GetCookies.AspNetCore: Live Cookie Declaration requires a paid GetCookies plan (Starter+). DomainId={DomainId}",
                    domainId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "GetCookies.AspNetCore: Failed to fetch JSON cookie declaration. Status={StatusCode}",
                    response.StatusCode);
                return null;
            }

            var declaration = await response.Content.ReadFromJsonAsync<CookieDeclaration>(_jsonOptions, cancellationToken);
            if (declaration is null)
            {
                return null;
            }

            var normalized = WithCategories(declaration);
            if (_options.DeclarationCacheMinutes > 0)
            {
                SetCachedDeclaration(cacheKey, domainId, normalized);
            }

            return normalized;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error fetching JSON cookie declaration.");
            return null;
        }
    }

    private static CookieDeclaration WithCategories(CookieDeclaration declaration)
    {
        if (declaration.Categories.Count > 0 || declaration.Cookies.Count == 0)
        {
            return declaration;
        }

        var grouped = declaration.Cookies
            .GroupBy(c => string.IsNullOrEmpty(c.Category) ? "unknown" : c.Category)
            .Select(g => new CookieCategory
            {
                Id = g.Key,
                Label = g.Key,
                Cookies = g.ToList()
            })
            .ToList();

        return declaration with { Categories = grouped };
    }

    public async Task<GetCookiesPluginStatus?> GetPluginStatusAsync(
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            return null;
        }

        var domainId = _options.DomainId.Trim();
        var lang = HeadScriptBuilder.ResolveLanguage(language, _options);
        var url = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/status?language={Uri.EscapeDataString(lang)}";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Get, url);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "GetCookies.AspNetCore: Failed to fetch plugin status. Status={StatusCode}",
                    response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<GetCookiesPluginStatus>(_jsonOptions, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error fetching plugin status.");
            return null;
        }
    }

    public async Task<GetCookiesMatchStyleResult> MatchSiteStyleAsync(
        string? siteUrl = null,
        bool apply = true,
        string paletteSource = "page",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            return new GetCookiesMatchStyleResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = _options.DomainId.Trim();
        var url = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/match-style";
        var payload = new
        {
            url = string.IsNullOrWhiteSpace(siteUrl) ? null : siteUrl.Trim(),
            palette_source = string.Equals(paletteSource, "logo", StringComparison.OrdinalIgnoreCase) ? "logo" : "page",
            apply
        };

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Post, url, payload);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesMatchStyleResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesMatchStyleResult>(_jsonOptions, cancellationToken);
            return (parsed ?? new GetCookiesMatchStyleResult()) with
            {
                Success = true,
                StatusCode = (int)response.StatusCode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error matching site style.");
            return new GetCookiesMatchStyleResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    public async Task<GetCookiesAppearanceUpdateResult> UpdateAppearanceAsync(
        GetCookiesAppearanceUpdate requestBody,
        CancellationToken cancellationToken = default)
    {
        if (requestBody is null)
        {
            throw new ArgumentNullException(nameof(requestBody));
        }

        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            return new GetCookiesAppearanceUpdateResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = _options.DomainId.Trim();
        var url = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/appearance";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Patch, url, requestBody);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesAppearanceUpdateResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesAppearanceUpdateResult>(_jsonOptions, cancellationToken);
            return (parsed ?? new GetCookiesAppearanceUpdateResult()) with
            {
                Success = true,
                StatusCode = (int)response.StatusCode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error updating banner appearance.");
            return new GetCookiesAppearanceUpdateResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    public async Task<GetCookiesDeclarationSettingsResult> UpdateDeclarationSettingsAsync(
        GetCookiesDeclarationSettingsUpdate requestBody,
        CancellationToken cancellationToken = default)
    {
        if (requestBody is null)
        {
            throw new ArgumentNullException(nameof(requestBody));
        }

        if (string.IsNullOrWhiteSpace(_options.DomainId))
        {
            return new GetCookiesDeclarationSettingsResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = _options.DomainId.Trim();
        var url = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/declaration";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Put, url, requestBody);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesDeclarationSettingsResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesDeclarationSettingsResult>(_jsonOptions, cancellationToken);
            InvalidateDomainCache(domainId);

            return (parsed ?? new GetCookiesDeclarationSettingsResult()) with
            {
                Success = true,
                StatusCode = (int)response.StatusCode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetCookies.AspNetCore: Error updating declaration settings.");
            return new GetCookiesDeclarationSettingsResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    private HttpRequestMessage CreatePluginRequest(HttpMethod method, string relativeUrl, object? jsonBody = null)
    {
        var request = new HttpRequestMessage(method, relativeUrl);
        var token = _options.ResolveApiToken();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.TryAddWithoutValidation("X-API-Key", token);
        }

        if (jsonBody is not null)
        {
            var json = JsonSerializer.Serialize(jsonBody, _jsonOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        return request;
    }

    private void SetCachedDeclaration<T>(string cacheKey, string domainId, T value)
    {
        var entryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(_options.DeclarationCacheMinutes))
            .AddExpirationToken(GetCacheToken(domainId));
        _cache.Set(cacheKey, value, entryOptions);
    }

    private IChangeToken GetCacheToken(string domainId)
    {
        var key = domainId.Trim().ToLowerInvariant();
        var cts = _cacheTokens.GetOrAdd(key, _ => new CancellationTokenSource());
        if (cts.IsCancellationRequested)
        {
            var fresh = new CancellationTokenSource();
            if (_cacheTokens.TryUpdate(key, fresh, cts))
            {
                cts.Dispose();
                cts = fresh;
            }
            else
            {
                fresh.Dispose();
                cts = _cacheTokens.GetOrAdd(key, _ => new CancellationTokenSource());
            }
        }
        return new CancellationChangeToken(cts.Token);
    }

    private void InvalidateDomainCache(string domainId)
    {
        var key = domainId.Trim().ToLowerInvariant();
        if (_cacheTokens.TryRemove(key, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            finally
            {
                cts.Dispose();
            }
        }
    }

    private static async Task<string> ReadErrorDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                {
                    return detail.GetString() ?? $"HTTP {(int)response.StatusCode}";
                }
            }
        }
        catch
        {
            // Ignore malformed error body
        }

        return $"Request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";
    }
}

public sealed record CookieDeclaration
{
    public string DomainId { get; init; } = string.Empty;
    public string Domain { get; init; } = string.Empty;
    public string Language { get; init; } = "en";
    public DateTime? LastScanDate { get; init; }
    public int TotalCookies { get; init; }
    public List<CookieCategory> Categories { get; init; } = new();
    public List<CookieInfo> Cookies { get; init; } = new();
}

public sealed record CookieCategory
{
    public string Id { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public List<CookieInfo> Cookies { get; init; } = new();
}

public sealed record CookieInfo
{
    public string Name { get; init; } = string.Empty;
    public string Provider { get; init; } = string.Empty;
    public string Domain { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Duration { get; init; } = string.Empty;
    public int? ExpiryDays { get; init; }
    public bool IsHttpOnly { get; init; }
    public bool IsSecure { get; init; }
}

internal sealed class SnakeCaseNamingPolicy : JsonNamingPolicy
{
#if NET8_0_OR_GREATER
    public static JsonNamingPolicy Instance => SnakeCaseLower;
#else
    public static readonly JsonNamingPolicy Instance = new SnakeCaseNamingPolicy();
#endif

    public override string ConvertName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        var sb = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    sb.Append('_');
                }
                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
