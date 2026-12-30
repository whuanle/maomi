using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Maomi.Demo.Tests;

/// <summary>通过实际业务接口和生成的文档验证示例配置。</summary>
public sealed class OpenScaleDemoTests
{
    /// <summary>基础示例对外提供天气接口，文档包含配置的地址和统一错误响应。</summary>
    [Fact]
    public Task BasicDocumentMatchesController() => DemoProcess.WebAsync("Maomi.OpenScale.Basic", async client =>
    {
        var weather = await client.GetFromJsonAsync<JsonElement>("/api/weather?days=2");
        Assert.Equal(2, weather.GetArrayLength());
        Assert.Equal("Sunny", weather[0].GetProperty("summary").GetString());
        var doc = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var servers = doc.GetProperty("servers").EnumerateArray().Select(x => x.GetProperty("url").GetString()).ToArray();
        Assert.Equal("https://api.example.com", servers[0]);
        Assert.Single(servers, url => url == client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        var responses = doc.GetProperty("paths").GetProperty("/api/weather").GetProperty("get").GetProperty("responses");
        var error = responses.GetProperty("500").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.Equal("#/components/schemas/ErrorResponse", error.GetProperty("$ref").GetString());
    }, "Development");

    /// <summary>交错请求三份文档时，路径和模型不能串到其它文档。</summary>
    [Fact]
    public Task DevelopmentDocumentsStayIsolated() => DemoProcess.WebAsync("Maomi.OpenScale.Faces", async client =>
    {
        await Task.WhenAll(Enumerable.Range(0, 4).SelectMany(_ => new[]
        {
            CheckDocumentAsync(client, "v1", "UserInfo", "/api/internal/user"),
            CheckDocumentAsync(client, "open", "PingResult", "/api/open/info", "/api/open/ping"),
            CheckDocumentAsync(client, "report", "ReportSummary", "/api/report")
        }));
        using var ui = await client.GetAsync(new Uri("/swagger/index.html", UriKind.Relative));
        ui.EnsureSuccessStatusCode();
    }, "Development");

    /// <summary>生产环境只开放 open 文档，业务路由仍正常响应。</summary>
    [Fact]
    public Task ProductionOnlyExposesOpenDocument() => DemoProcess.WebAsync("Maomi.OpenScale.Faces", async client =>
    {
        await CheckDocumentAsync(client, "open", "PingResult", "/api/open/info", "/api/open/ping");
        string[] hiddenPaths = ["/openapi/v1.json", "/openapi/report.json", "/swagger/index.html"];
        foreach (var path in hiddenPaths)
        {
            using var hidden = await client.GetAsync(new Uri(path, UriKind.Relative));
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        }

        var ping = await client.GetFromJsonAsync<JsonElement>("/api/open/ping");
        Assert.Equal("Maomi.OpenScale.Faces", ping.GetProperty("service").GetString());
        var report = await client.GetFromJsonAsync<JsonElement>("/api/report");
        Assert.Equal("日报表", report.GetProperty("name").GetString());
    });

    private static async Task CheckDocumentAsync(HttpClient client, string name, string model, params string[] paths)
    {
        var doc = await client.GetFromJsonAsync<JsonElement>($"/openapi/{name}.json");
        var operations = doc.GetProperty("paths").EnumerateObject().Select(x => x.Name);
        Assert.Equal(paths, operations.Order(StringComparer.Ordinal));
        var schemas = doc.GetProperty("components").GetProperty("schemas");
        Assert.Equal(new[] { "ErrorResponse", model }, schemas.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
    }
}
