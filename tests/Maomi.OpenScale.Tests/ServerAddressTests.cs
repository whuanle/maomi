using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSwag;
using Xunit;

namespace Maomi.OpenScale.Tests;

/// <summary>通过 NSwag HTTP 中间件验证最终输出的服务器列表。</summary>
public sealed class ServerAddressTests
{
    /// <summary>外部地址优先，本机地址可关闭，重复地址只出现一次。</summary>
    /// <param name="external">配置的外部地址。</param>
    /// <param name="includeLocal">是否保留本机地址。</param>
    /// <param name="expected">按顺序返回的地址。</param>
    [Theory]
    [InlineData(null, true, "http://localhost")]
    [InlineData(null, false, "")]
    [InlineData("https://api.example.com/root", false, "https://api.example.com/root")]
    [InlineData("https://api.example.com/root", true, "https://api.example.com/root,http://localhost")]
    [InlineData("http://localhost", true, "http://localhost")]
    public async Task DocumentsRespectServerOptions(string? external, bool includeLocal, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        await using var app = CreateApp(external, includeLocal);
        app.UseOpenScale();
        await app.StartAsync();
        using var client = app.GetTestClient();
        foreach (var name in new[] { "v1", "open" })
        {
            var urls = await ReadServersAsync(client, name);
            Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), urls);
        }
    }

    /// <summary>验证 NSwag 使用当前 YamlDotNet 版本读写 HTTP 文档时能保留服务器和路由。</summary>
    [Fact]
    public async Task DocumentCanRoundTripThroughYaml()
    {
        const string external = "https://api.example.com";
        await using var app = CreateApp(external, false);
        app.UseOpenScale();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var document = await OpenApiDocument.FromJsonAsync(await client.GetStringAsync("/openapi/open.json"));
        var restored = await OpenApiYamlDocument.FromYamlAsync(document.ToYaml());
        Assert.Equal(external, Assert.Single(restored.Servers).Url);
        Assert.Contains("/api/open/ping", restored.Paths.Keys);
    }

    /// <summary>调用方最后处理文档，可以替换框架提供的地址。</summary>
    [Fact]
    public async Task CallerCanReplaceConfiguredAddresses()
    {
        const string external = "https://api.example.com";
        await using var app = CreateApp(external, false);
        string? seen = null;
        app.UseOpenScale(settings => settings.PostProcess = (document, request) =>
        {
            seen = document.Servers.Single().Url;
            document.Servers.Clear();
            document.Servers.Add(new OpenApiServer { Url = "https://custom.example.com" });
        });
        await app.StartAsync();
        using var client = app.GetTestClient();
        var urls = await ReadServersAsync(client, "v1");
        Assert.Equal(external, seen);
        Assert.Equal("https://custom.example.com", Assert.Single(urls));
    }

    private static WebApplication CreateApp(string? external, bool includeLocal)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddOpenScale(options =>
        {
            options.ServerUrl = external;
            options.IncludeLocalServerAddresses = includeLocal;
            options.Documents.Add(new OpenScaleDocumentOptions
            {
                DocumentName = "open",
                Title = "Open",
                IncludePathPrefixes = { "/api/open" }
            });
        });
        var app = builder.Build();
        app.MapGet("/api/open/ping", () => "pong");
        return app;
    }

    private static async Task<string?[]> ReadServersAsync(HttpClient client, string name)
    {
        var doc = await client.GetFromJsonAsync<JsonElement>($"/openapi/{name}.json");
        return doc.TryGetProperty("servers", out var servers)
            ? servers.EnumerateArray().Select(s => s.GetProperty("url").GetString()).ToArray()
            : [];
    }
}
