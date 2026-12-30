using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Maomi.I18n.Tests;

/// <summary>非 Web 本地化工厂的作用域及兼容性测试.</summary>
public sealed class ScopedLocalizerFactoryTests
{
    /// <summary>同一作用域内工厂与直接注入复用相同的本地化器，不同作用域的语言互不影响.</summary>
    [Fact]
    public void CreateUsesCallerScopeForBothOverloads()
    {
        var services = new ServiceCollection();
        services.AddI18n();
        services.AddI18nResource(factory =>
        {
            factory.Add(Translation("en-US", "Hello {0}"));
            factory.Add(Translation("zh-CN", "你好 {0}"));
        });
        using var root = services.BuildServiceProvider(validateScopes: true);
        using var first = root.CreateScope();
        using var second = root.CreateScope();
        var a = first.ServiceProvider;
        var b = second.ServiceProvider;
        var context = a.GetRequiredService<I18nContext>();
        context.Culture = CultureInfo.GetCultureInfo("en-US");
        b.GetRequiredService<I18nContext>().Culture = CultureInfo.GetCultureInfo("zh-CN");
        var factory = a.GetRequiredService<IStringLocalizerFactory>();
        var other = b.GetRequiredService<IStringLocalizerFactory>();
        Assert.Same(factory, a.GetRequiredService<IStringLocalizerFactory>());
        Assert.NotSame(factory, other);

        var typed = factory.Create(typeof(ScopedLocalizerFactoryTests));
        var named = factory.Create("test", "location");
        Assert.Same(a.GetRequiredService<IStringLocalizer<ScopedLocalizerFactoryTests>>(), typed);
        Assert.Same(a.GetRequiredService<IStringLocalizer>(), named);
        Assert.NotSame(typed, other.Create(typeof(ScopedLocalizerFactoryTests)));
        Assert.Equal("Hello A", typed["title", "A"].Value);
        Assert.Equal("你好 B", other.Create("test", "location")["title", "B"].Value);
        Assert.Equal("Hello C", named["title", "C"].Value);
        context.Culture = CultureInfo.GetCultureInfo("zh-CN");
        Assert.Equal("你好 D", typed["title", "D"].Value);
    }

    /// <summary>工厂与调用方复用同一个异步资源，且仅由调用方释放.</summary>
    [Fact]
    public async Task CallerOwnsLazyResourceAndFactoryLifetime()
    {
        var services = new ServiceCollection();
        services.AddI18n();
        var created = 0;
        var disposed = 0;
        services.AddScoped(sp =>
        {
            created++;
            return new AsyncResource<ScopedLocalizerFactoryTests>(sp.GetRequiredService<I18nContext>().Culture, () => disposed++);
        });
        services.AddI18nResource(f => f.AddServiceType(typeof(AsyncResource<ScopedLocalizerFactoryTests>)));
        await using var root = services.BuildServiceProvider(validateScopes: true);
        IStringLocalizerFactory factory;
        await using (var scope = root.CreateAsyncScope())
        {
            factory = scope.ServiceProvider.GetRequiredService<IStringLocalizerFactory>();
            var named = factory.Create("test", "location");
            var typed = factory.Create(typeof(ScopedLocalizerFactoryTests));
            Assert.Equal(0, created);
            Assert.Equal("value", named["key"].Value);
            Assert.Equal("value", typed["key"].Value);
            Assert.Equal(1, created);
            Assert.Equal(0, disposed);
        }

        Assert.Equal(1, disposed);
        Assert.Throws<ObjectDisposedException>(() => factory.Create("test", "location"));
    }

    /// <summary>手动构造的旧入口仍可查询，临时作用域覆盖延迟加载和枚举.</summary>
    [Fact]
    public void OriginalConstructorReleasesTemporaryScopes()
    {
        var services = new ServiceCollection();
        services.AddI18n();
        var disposed = 0;
        services.AddScoped(sp => new DisposableResource<ScopedLocalizerFactoryTests>(
            sp.GetRequiredService<I18nContext>().Culture, () => disposed++));
        services.AddI18nResource(f => f.AddServiceType(typeof(DisposableResource<ScopedLocalizerFactoryTests>)));
        using var root = services.BuildServiceProvider(validateScopes: true);
        var factory = new I18nStringLocalizerFactory(root.GetRequiredService<IServiceScopeFactory>());
        var named = factory.Create("test", "location");
        Assert.Equal("value", named["key"].Value);
        Assert.Equal(1, disposed);
        var typed = factory.Create(typeof(ScopedLocalizerFactoryTests));
        Assert.Equal("hello A", typed["message", "A"].Value);
        Assert.Equal(2, disposed);
        using (var iterator = typed.GetAllStrings(false).GetEnumerator())
        {
            Assert.True(iterator.MoveNext());
            Assert.Equal(2, disposed);
        }

        Assert.Equal(3, disposed);
        Assert.Throws<FormatException>(() => typed["message", Array.Empty<object>()]);
        Assert.Equal(4, disposed);
    }

    private static DictionaryResource<ScopedLocalizerFactoryTests> Translation(string culture, string text)
        => new(CultureInfo.GetCultureInfo(culture), new Dictionary<string, object> { ["title"] = text }, typeof(ScopedLocalizerFactoryTests).Assembly);

    private sealed class AsyncResource<T>(CultureInfo culture, Action onDisposed)
        : DictionaryResource<T>(culture, new Dictionary<string, object> { ["key"] = "value" }, typeof(T).Assembly), IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            onDisposed();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class DisposableResource<T>(CultureInfo culture, Action onDisposed)
        : DictionaryResource<T>(culture, new Dictionary<string, object> { ["key"] = "value", ["message"] = "hello {0}" }, typeof(T).Assembly), IDisposable
    {
        public void Dispose() => onDisposed();
    }
}
