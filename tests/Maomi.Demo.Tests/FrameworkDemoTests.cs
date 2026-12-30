using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Demo5.GrpcApi;
using Grpc.Core;
using Grpc.Net.Client;
using Xunit;

namespace Maomi.Demo.Tests;

/// <summary>通过示例的真实入口、容器和网络协议验证框架行为。</summary>
public sealed class FrameworkDemoTests
{
    /// <summary>控制器通过跨程序集模块扫描取得作用域服务。</summary>
    [Fact]
    public Task ModulesResolveApplicationServices() => DemoProcess.WebAsync("Demo1.Api", async client =>
    {
        await Task.WhenAll(Enumerable.Range(0, 24).Select(async i =>
        {
            var result = await client.GetFromJsonAsync<int>($"/Index?a={i}&b=-7");
            Assert.Equal(i - 7, result);
        }));
    }, "Development");

    /// <summary>生成器为依赖、键控服务和构造函数生成可执行的注册计划。</summary>
    [Fact]
    public async Task GeneratedModulePlanRuns()
    {
        var output = await DemoProcess.ConsoleAsync("Demo10.Console");
        Assert.Contains("InfrastructureModule -> ApplicationModule -> RootModule", output, StringComparison.Ordinal);
        Assert.Contains("SystemClock (Scoped)", output, StringComparison.Ordinal);
        Assert.Contains("MemoryCacheService (Singleton)", output, StringComparison.Ordinal);
        Assert.Contains("IKeyedRepo[mysql] -> mysql", output, StringComparison.Ordinal);
        Assert.Contains("IKeyedRepo[redis] -> redis", output, StringComparison.Ordinal);
        Assert.Contains("StorageService，后端 = mysql", output, StringComparison.Ordinal);
        Assert.Contains("RegisterFromModuleService", output, StringComparison.Ordinal);
        Assert.Contains("RootModule 已从容器解析 -> True", output, StringComparison.Ordinal);
    }

    /// <summary>主程序与类库使用同名键时，语言和程序集必须同时匹配。</summary>
    [Fact]
    public async Task ConsoleUsesAssemblySpecificResources()
    {
        var output = await DemoProcess.ConsoleAsync("Demo5.Console");
        string[] expected = ["console en-US", "lib en-US", "console zh-CN", "lib zh-CN"];
        Assert.Equal(expected, output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>交错请求使用不同的语言来源，校验优先级、默认回退和响应语言头。</summary>
    [Fact]
    public Task ConcurrentRequestsKeepTheirCulture() => DemoProcess.WebAsync("Demo5.Api", async client =>
    {
        (string Path, string? Cookie, string Header, string Culture)[] cases =
        [
            ("/?culture=en-US&ui-culture=en-US", "zh-CN", "zh-CN", "en-US"),
            ("/?culture=zh-CN&ui-culture=zh-CN", "en-US", "en-US", "zh-CN"),
            ("/", "en-US", "zh-CN", "en-US"),
            ("/", null, "fr-FR", "zh-CN"),
            ("/", null, "en-US", "en-US"),
            ("/", null, "zh-CN", "zh-CN")
        ];
        await Task.WhenAll(Enumerable.Range(0, 96).Select(async i =>
        {
            var (path, cookie, header, culture) = cases[i % cases.Length];
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.AcceptLanguage.ParseAdd(header);
            if (cookie != null)
            {
                request.Headers.Add("Cookie", $".AspNetCore.Culture=c={cookie}|uic={cookie}");
            }

            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            Assert.Equal(culture, Assert.Single(response.Content.Headers.ContentLanguage));
            Assert.Equal(culture == "en-US" ? "Product name" : "商品名称", await response.Content.ReadAsStringAsync());
        }));
    });

    /// <summary>异常过滤器应返回本地化业务错误并正确填入本次请求的参数。</summary>
    [Fact]
    public Task HttpErrorsUseRequestArguments() => DemoProcess.WebAsync("Demo5.HttpApi", async client =>
    {
        const string path = "/WeatherForecast/create_user";
        Assert.Equal("创建成功", await client.GetStringAsync(new Uri($"{path}?userName=demo&email=demo%40example.org", UriKind.Relative)));
        await Task.WhenAll(Enumerable.Range(0, 16).Select(async i =>
        {
            var english = i % 2 == 0;
            var culture = english ? "en-US" : "zh-CN";
            using var response = await client.GetAsync(new Uri($"{path}?userName=demo&email=invalid{i}&culture={culture}&ui-culture={culture}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(500, body.GetProperty("code").GetInt32());
            var prefix = english ? "Mailbox format error" : "邮箱格式错误";
            Assert.Equal($"{prefix}invalid{i}", body.GetProperty("message").GetString());
        }));
    });

    /// <summary>使用示例自己的 proto 调用真实 HTTP/2 服务，检查正常返回和多语言错误详情。</summary>
    [Fact]
    public Task GrpcInterceptorTranslatesErrors() => DemoProcess.WebAsync("Demo5.GrpcApi", async client =>
    {
        using var channel = GrpcChannel.ForAddress(client.BaseAddress!, new GrpcChannelOptions { HttpClient = client });
        var greeter = new Greeter.GreeterClient(channel);
        var reply = await greeter.SayHelloAsync(new HelloRequest { Name = "Maomi" });
        Assert.Equal("Hello Maomi", reply.Message);
        string[] cultures = ["en-US", "zh-CN"];
        foreach (string culture in cultures)
        {
            var headers = new Metadata { { "accept-language", culture } };
            var error = await Assert.ThrowsAsync<RpcException>(() =>
                greeter.SayHelloAsync(new HelloRequest { Name = "error" }, headers).ResponseAsync);
            Assert.Equal(StatusCode.Internal, error.StatusCode);
            Assert.Equal(culture == "en-US" ? "The user did not enter the mobile phone number" : "用户未填写手机号", error.Status.Detail);
        }
    });
}
