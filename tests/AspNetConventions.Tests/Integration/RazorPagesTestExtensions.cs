using System.Text.RegularExpressions;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Hosts the Razor Pages of this test project and sends requests to them.
/// </summary>
internal static partial class RazorPagesTestExtensions
{
    public static Task<WebApplication> StartPagesAsync(Action<AspNetConventionOptions>? configure = null)
        => TestApp.StartAsync(
            builder => builder.Services
                .AddRazorPages()
                .ConfigureApplicationPartManager(manager =>
                    manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)))
                .AddAspNetConventions(options =>
                {
                    options.Route.CaseStyle = CasingStyle.KebabCase;
                    configure?.Invoke(options);
                }),
            app => app.MapRazorPages());

    public static async Task<string> GetAsync(this WebApplication app, string url)
    {
        using var client = app.GetTestClient();
        return (await client.GetStringAsync(new Uri(url, UriKind.Relative))).Trim();
    }

    public static async Task<string> PostAsync(this WebApplication app, string url, params (string Name, string Value)[] fields)
    {
        using var client = app.GetTestClient();
        using var content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
        using var response = await client.PostAsync(new Uri(url, UriKind.Relative), content);
        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Renders a page and posts a value for each of its inputs, as a browser does.
    /// </summary>
    public static async Task<string> SubmitAsync(this WebApplication app, string url, params string[] values)
    {
        var names = InputName().Matches(await app.GetAsync(url)).Select(m => m.Groups[1].Value);
        return await app.PostAsync(url, names.Zip(values).ToArray());
    }

    [GeneratedRegex("name=\"([^\"]+)\"")]
    private static partial Regex InputName();
}
