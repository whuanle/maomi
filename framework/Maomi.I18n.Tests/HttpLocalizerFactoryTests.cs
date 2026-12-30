using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;

namespace Maomi.I18n.Tests;

/// <summary>Web 本地化工厂的请求隔离与资源释放.</summary>
public sealed class HttpLocalizerFactoryTests
{
    /// <summary>Web 注册只替换本次 AddI18n 追加的工厂，保留应用先前注册的工厂.</summary>
    [Fact]
    public void WebRegistrationPreservesExistingFactoryAndUsesSingleton()
    {
        var services = new ServiceCollection();
        var existing = new Moq.Mock<IStringLocalizerFactory>().Object;
        services.AddSingleton(existing);
        services.AddI18nAspNetCore();
        using var root = services.BuildServiceProvider(validateScopes: true);
        var factory = root.GetRequiredService<IStringLocalizerFactory>();

        Assert.NotSame(existing, factory);
        Assert.Collection(root.GetServices<IStringLocalizerFactory>(),
            first => Assert.Same(existing, first),
            second => Assert.Same(factory, second));
        using var scope = root.CreateScope();
        Assert.Same(factory, scope.ServiceProvider.GetRequiredService<IStringLocalizerFactory>());
    }

    /// <summary>工厂可以在请求前创建本地化器，同一实例在每次调用时使用当前请求的作用域.</summary>
    [Fact]
    public void FactoryUsesCurrentRequestForBothOverloads()
    {
        var services = new ServiceCollection();
        var accessor = new HttpContextAccessor();
        services.AddSingleton<IHttpContextAccessor>(accessor);
        services.AddI18nAspNetCore();
        var disposed = 0;
        services.AddScoped(sp => new DisposableDictionary<ValidationRequest>(
            sp.GetRequiredService<I18nContext>().Culture, () => disposed++));
        services.AddI18nResource(f => f.AddServiceType(typeof(DisposableDictionary<ValidationRequest>)));
        using var root = services.BuildServiceProvider(validateScopes: true);
        var factory = root.GetRequiredService<IStringLocalizerFactory>();
        var typed = factory.Create(typeof(ValidationRequest));
        var named = factory.Create("validation", "test");
        var ids = new HashSet<string>();

        for (var i = 0; i < 2; i++)
        {
            using var scope = root.CreateScope();
            accessor.HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            try
            {
                Assert.Same(factory, scope.ServiceProvider.GetRequiredService<IStringLocalizerFactory>());
                var direct = scope.ServiceProvider.GetRequiredService<IStringLocalizer<ValidationRequest>>();
                var id = direct["id"].Value;
                Assert.True(ids.Add(id));
                Assert.Equal(id, typed["id"].Value);
                Assert.Equal(id, named["id"].Value);
                Assert.Equal(id, Assert.Single(typed.GetAllStrings(false)).Value);
                Assert.Equal(id, Assert.Single(named.GetAllStrings(true)).Value);
                Assert.Equal("missing A", typed["missing {0}", "A"].Value);
                Assert.Equal("missing B", named["missing {0}", "B"].Value);
                Assert.Equal(i, disposed);
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }

        Assert.Equal(2, disposed);
    }

    /// <summary>Web 应用在没有 HTTP 请求时仍可使用默认语言的静态资源.</summary>
    [Fact]
    public void FactorySupportsDefaultCultureOutsideRequests()
    {
        var services = new ServiceCollection();
        services.AddI18nAspNetCore("zh-CN");
        services.AddI18nResource(f => f.Add(Translation("zh-CN", "请输入名称")));
        using var root = services.BuildServiceProvider(validateScopes: true);
        var factory = root.GetRequiredService<IStringLocalizerFactory>();

        Assert.Equal("请输入名称", factory.Create(typeof(ValidationRequest))["required"].Value);
        var named = factory.Create("validation", "test");
        Assert.Equal("请输入名称", named["required"].Value);
        Assert.Equal("请输入名称", Assert.Single(named.GetAllStrings(false)).Value);
    }

    /// <summary>请求外的临时作用域覆盖枚举过程，提前停止和格式化异常都能释放资源.</summary>
    [Fact]
    public void FactoryDisposesTemporaryScopesOnEarlyExit()
    {
        var services = new ServiceCollection();
        services.AddI18nAspNetCore();
        var disposed = 0;
        services.AddScoped(sp => new DisposableDictionary<ValidationRequest>(
            sp.GetRequiredService<I18nContext>().Culture, () => disposed++));
        services.AddI18nResource(f => f.AddServiceType(typeof(DisposableDictionary<ValidationRequest>)));
        using var root = services.BuildServiceProvider(validateScopes: true);
        var localizer = root.GetRequiredService<IStringLocalizerFactory>().Create(typeof(ValidationRequest));

        using (var iterator = localizer.GetAllStrings(false).GetEnumerator())
        {
            Assert.True(iterator.MoveNext());
            Assert.Equal(0, disposed);
        }

        Assert.Equal(1, disposed);
        Assert.Throws<FormatException>(() => localizer["invalid {", "value"]);
        Assert.Equal(2, disposed);
    }

    /// <summary>MVC 缓存验证器后仍按请求翻译，异步资源在请求结束时释放.</summary>
    [Fact]
    public async Task ModelValidationUsesEachRequestsCultureAndScopedResources()
    {
        const int requestCount = 18;
        var tracker = new ResourceTracker(requestCount);
        using var host = await new HostBuilder()
            .UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            })
            .ConfigureWebHost(web => web.UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddI18nAspNetCore();
                    services.AddControllers().AddApplicationPart(typeof(ValidationController).Assembly).AddI18nDataAnnotation();
                    services.AddScoped(sp => new RequestResource<ValidationRequest>(tracker, sp.GetRequiredService<I18nContext>()));
                    services.AddI18nResource(f =>
                    {
                        f.Add(Translation("en-US", "Name required"));
                        f.Add(Translation("zh-CN", "请输入名称"));
                        f.AddServiceType(typeof(RequestResource<ValidationRequest>));
                    });
                })
                .Configure(app =>
                {
                    app.UseI18n();
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                }))
            .StartAsync();
        using var client = host.GetTestClient();

        async Task<string> ValidateAsync(int index)
        {
            var english = index % 2 == 0;
            var culture = english ? "en-US" : "zh-CN";
            using var response = await client.PostAsJsonAsync($"/validation?culture={culture}&ui-culture={culture}", new { });
            response.EnsureSuccessStatusCode();
            var parts = (await response.Content.ReadAsStringAsync()).Split('|');
            Assert.Equal(english ? "Name required" : "请输入名称", parts[0]);
            Assert.StartsWith(culture, parts[1], StringComparison.Ordinal);
            Assert.Equal(parts[1], parts[2]);
            return parts[1];
        }

        var first = await ValidateAsync(0);
        var second = await ValidateAsync(1);
        var concurrent = await Task.WhenAll(Enumerable.Range(2, requestCount - 2).Select(ValidateAsync));
        Assert.Equal(requestCount, concurrent.Append(first).Append(second).Distinct().Count());
        await tracker.AllDisposed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(requestCount, tracker.Created);
        Assert.Equal(requestCount, tracker.Disposed);
    }

    private static DictionaryResource<ValidationRequest> Translation(string culture, string text)
        => new(CultureInfo.GetCultureInfo(culture), new Dictionary<string, object> { ["required"] = text }, typeof(ValidationRequest).Assembly);

    private sealed class DisposableDictionary<T>(CultureInfo culture, Action onDisposed)
        : DictionaryResource<T>(culture, new Dictionary<string, object> { ["id"] = Guid.NewGuid().ToString() }, typeof(T).Assembly), IDisposable
    {
        public void Dispose() => onDisposed();
    }

    private sealed class ResourceTracker(int expected)
    {
        public readonly TaskCompletionSource AllDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Created;
        public int Disposed;

        public void OnDisposed()
        {
            if (Interlocked.Increment(ref Disposed) == expected)
            {
                AllDisposed.TrySetResult();
            }
        }
    }

    private sealed class RequestResource<T>(ResourceTracker tracker, I18nContext context) : I18nResource<T>, IAsyncDisposable
    {
        private readonly int _id = Interlocked.Increment(ref tracker.Created);

        public CultureInfo SupportedCulture => context.Culture;

        public LocalizedString Get(string culture, string name) => new(name, $"{culture}-{_id}");

        public LocalizedString Get(string culture, string name, params object[] arguments) => Get(culture, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => Array.Empty<LocalizedString>();

        public ValueTask DisposeAsync()
        {
            tracker.OnDisposed();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>验证模型.</summary>
public sealed class ValidationRequest
{
    /// <summary>静态资源验证消息.</summary>
    [Required(ErrorMessage = "required")]
    public string? Name { get; set; }

    /// <summary>请求作用域资源验证消息.</summary>
    [Required(ErrorMessage = "dynamic")]
    public string? Code { get; set; }
}

/// <summary>比较 MVC 验证消息与当前请求直接解析的翻译.</summary>
public sealed class ValidationController : ControllerBase
{
    /// <summary>返回两个验证结果及当前请求的资源标识.</summary>
    [HttpPost("/validation")]
    public string ValidateRequest([FromBody] ValidationRequest request, [FromServices] IStringLocalizer<ValidationRequest> localizer)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        var name = ModelState[nameof(request.Name)]!.Errors.Single().ErrorMessage;
        var code = ModelState[nameof(request.Code)]!.Errors.Single().ErrorMessage;
        return $"{name}|{code}|{localizer["dynamic"].Value}";
    }
}
