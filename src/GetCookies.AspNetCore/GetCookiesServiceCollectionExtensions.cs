using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GetCookies.AspNetCore;

/// <summary>
/// Service registration and middleware extensions for GetCookies ASP.NET Core &amp; Blazor.
/// </summary>
public static class GetCookiesServiceCollectionExtensions
{
    public static IServiceCollection AddGetCookies(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "GetCookies")
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }
        if (configuration is null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        var section = configuration.GetSection(sectionName);
        if (!section.Exists() && string.Equals(sectionName, "GetCookies", StringComparison.Ordinal))
        {
            var legacy = configuration.GetSection("GetCookie");
            if (legacy.Exists())
            {
                section = legacy;
            }
        }

        services.Configure<GetCookiesOptions>(section);
        return RegisterCore(services);
    }

    public static IServiceCollection AddGetCookies(
        this IServiceCollection services,
        Action<GetCookiesOptions> configure)
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        services.Configure(configure);
        return RegisterCore(services);
    }

    /// <summary>
    /// Adds Global Privacy Control (<c>Sec-GPC</c> / <c>DNT</c>) detection to the request pipeline.
    /// </summary>
    public static IApplicationBuilder UseGetCookies(this IApplicationBuilder app)
    {
        if (app is null)
        {
            throw new ArgumentNullException(nameof(app));
        }
        return app.UseMiddleware<GetCookiesMiddleware>();
    }

    private static IServiceCollection RegisterCore(IServiceCollection services)
    {
        if (services.Any(d => d.ServiceType == typeof(GetCookiesAspNetCoreMarker)))
        {
            return services;
        }

        services.AddSingleton<GetCookiesAspNetCoreMarker>();
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddHttpClient<IGetCookiesClient, GetCookiesClient>();
        services.AddTransient<ITagHelperComponent, GetCookiesHeadTagHelperComponent>();
        return services;
    }

    private sealed class GetCookiesAspNetCoreMarker
    {
    }
}
