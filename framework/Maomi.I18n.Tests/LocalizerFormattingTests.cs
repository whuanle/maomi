using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Maomi.I18n.Tests;

/// <summary>本地化器的资源优先级、格式化及回退行为.</summary>
public sealed class LocalizerFormattingTests
{
    /// <summary>静态资源优先，容器中的当前语言和默认语言都能接收格式化参数.</summary>
    [Fact]
    public void FormattedLookupUsesTheSelectedTranslation()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("en-US") };
        var factory = I18nHelper.CreateFactory();
        factory.Add(new DictionaryResource(context.Culture, new Dictionary<string, object>
        {
            ["title"] = "Static {0}"
        }));
        var current = new DictionaryResource(context.Culture, new Dictionary<string, object>
        {
            ["title"] = "Service {0}",
            ["order"] = "{1} / {0:D3}",
            ["plain"] = "Ready",
            ["escaped"] = "{{{0}}}"
        });
        var fallback = new DictionaryResource<LocalizerFormattingTests>(
            CultureInfo.GetCultureInfo("zh-CN"),
            new Dictionary<string, object> { ["greeting"] = "你好，{0}" },
            typeof(LocalizerFormattingTests).Assembly);
        factory.AddServiceType(current.GetType()).AddServiceType(fallback.GetType());
        using var provider = new ServiceCollection().AddSingleton(current).AddSingleton(fallback).BuildServiceProvider();
        var localizer = I18nHelper.CreateStringLocalizer(context, factory, provider, "zh-CN");

        Assert.Equal("Static A", localizer["title", "A"].Value);
        Assert.Equal("B / 007", localizer["order", 7, "B"].Value);
        Assert.Equal("C / 009", localizer["order", 9, "C"].Value);
        Assert.Equal("{1} / {0:D3}", localizer["order"].Value);
        Assert.Equal("Ready", localizer["plain", "ignored"].Value);
        Assert.Equal("{ok}", localizer["escaped", "ok"].Value);
        Assert.Equal("你好，张三", localizer["greeting", "张三"].Value);
    }

    /// <summary>前一阶段未命中时不应尝试格式化资源键.</summary>
    [Fact]
    public void ServiceHitDoesNotFormatTheKey()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("zh-CN") };
        var resource = new DictionaryResource(context.Culture, new Dictionary<string, object> { ["key{"] = "你好，{0}" });
        var factory = I18nHelper.CreateFactory().AddServiceType(resource.GetType());
        using var provider = new ServiceCollection().AddSingleton(resource).BuildServiceProvider();
        var localizer = I18nHelper.CreateStringLocalizer(context, factory, provider, "zh-CN");

        var result = localizer["key{", "张三"];
        Assert.False(result.ResourceNotFound);
        Assert.Equal("key{", result.Name);
        Assert.Equal("你好，张三", result.Value);
        Assert.Throws<FormatException>(() => localizer["missing{", "张三"]);
    }

    /// <summary>所有阶段都未命中时，键名仅格式化一次，保留原始名称和未命中标记.</summary>
    [Theory]
    [InlineData("zh-CN", false)]
    [InlineData("en-US", false)]
    [InlineData("zh-CN", true)]
    [InlineData("en-US", true)]
    public void MissingKeyIsFormattedOnce(string language, bool typed)
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo(language) };
        using var provider = new ServiceCollection().BuildServiceProvider();
        var factory = I18nHelper.CreateFactory();
        IStringLocalizer localizer = typed
            ? new I18nStringLocalizer<LocalizerFormattingTests>(context, factory, provider, new LocalizationOptions())
            : I18nHelper.CreateStringLocalizer(context, factory, provider, "zh-CN");
        var argument = new CountingArgument();

        var result = localizer["missing {0}", argument];

        Assert.True(result.ResourceNotFound);
        Assert.Equal("missing {0}", result.Name);
        Assert.Equal("missing value", result.Value);
        Assert.Equal(1, argument.Calls);
    }

    /// <summary>泛型查找只解析同程序集服务，静态命中时保持延迟加载，回退时只查容器.</summary>
    [Fact]
    public void TypedLookupFiltersAssembliesAndDefersServiceResolution()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("en-US") };
        var fallback = CultureInfo.GetCultureInfo("fr-FR");
        var assembly = typeof(LocalizerFormattingTests).Assembly;
        var factory = I18nHelper.CreateFactory();
        factory.Add(new DictionaryResource<string>(context.Culture,
            new Dictionary<string, object> { ["key{"] = "other assembly" }, typeof(string).Assembly));
        factory.Add(new DictionaryResource<LocalizerFormattingTests>(context.Culture,
            new Dictionary<string, object> { ["title"] = "Title {0}" }, assembly));
        factory.Add(new DictionaryResource<LocalizerFormattingTests>(fallback,
            new Dictionary<string, object> { ["key{"] = "static {0}" }, assembly));
        factory.AddServiceType(typeof(DictionaryResource<string>));
        factory.AddServiceType(typeof(DictionaryResource<I18nStringLocalizerTests>));
        var resolutions = 0;
        using var provider = new ServiceCollection().AddSingleton(_ =>
        {
            resolutions++;
            return new DictionaryResource<I18nStringLocalizerTests>(fallback,
                new Dictionary<string, object> { ["key{"] = "service {0}" }, assembly);
        }).BuildServiceProvider();
        var localizer = new I18nStringLocalizer<LocalizerFormattingTests>(
            context, factory, provider, new LocalizationOptions { DefaultLanguage = fallback.Name });

        Assert.Equal("Title A", localizer["title", "A"].Value);
        Assert.Equal(0, resolutions);
        Assert.Equal("service B", localizer["key{", "B"].Value);
        Assert.Equal("service {0}", localizer["key{"].Value);
        Assert.Equal(1, resolutions);
        context.Culture = fallback;
        Assert.Equal("static C", localizer["key{", "C"].Value);
    }

    /// <summary>带参查找保留转义和格式异常，静态命中无需解析容器服务.</summary>
    [Fact]
    public void StaticLookupPreservesFormatRulesAndLazyResolution()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("zh-CN") };
        var resource = new DictionaryResource(context.Culture, new Dictionary<string, object>
        {
            ["plain"] = "Ready",
            ["escaped"] = "{{ok}}",
            ["invalid"] = "bad}",
            ["template"] = "{0}"
        });
        var factory = I18nHelper.CreateFactory().Add(resource).AddServiceType(typeof(DictionaryResource));
        using var provider = new ServiceCollection().BuildServiceProvider();
        var localizer = I18nHelper.CreateStringLocalizer(context, factory, provider, "zh-CN");

        Assert.Same(localizer["plain"], localizer["plain", "ignored"]);
        Assert.Equal("{{ok}}", localizer["escaped"].Value);
        Assert.Equal("{ok}", localizer["escaped", Array.Empty<object>()].Value);
        Assert.Throws<FormatException>(() => localizer["invalid", "value"]);
        Assert.Throws<FormatException>(() => localizer["template", Array.Empty<object>()]);
        Assert.Throws<ArgumentNullException>(() => localizer["plain", (object[])null!]);
        Assert.True(resource.Get("zh-CN", "missing", "value").ResourceNotFound);
        Assert.True(resource.Get("en-US", "plain").ResourceNotFound);
    }

    /// <summary>字典派生类仍可区分普通和带参查询，泛型资源保留程序集限制.</summary>
    [Fact]
    public void DictionarySubclassesKeepTheirLookupRules()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("en-US") };
        var factory = I18nHelper.CreateFactory();
        factory.Add(new DictionaryResource<LocalizerFormattingTests>(
            context.Culture, new Dictionary<string, object> { ["key"] = "wrong assembly" }, typeof(string).Assembly));
        factory.AddServiceType(typeof(CustomResource));
        using var provider = new ServiceCollection().AddSingleton(new CustomResource(context.Culture)).BuildServiceProvider();
        var localizer = I18nHelper.CreateStringLocalizer(context, factory, provider, "zh-CN");

        Assert.Equal("ordinary", localizer["key"].Value);
        Assert.Equal("formatted 0", localizer["key", Array.Empty<object>()].Value);
        Assert.Equal("formatted 1", localizer["key", "value"].Value);
    }

    /// <summary>直接调用泛型字典时，普通查询保留模板，带参查询按原有规则格式化.</summary>
    [Fact]
    public void TypedDictionaryPublicGetPreservesHit()
    {
        var resource = new DictionaryResource<LocalizerFormattingTests>(
            CultureInfo.GetCultureInfo("en-US"),
            new Dictionary<string, object> { ["key"] = "Hello {0:D3}" },
            typeof(LocalizerFormattingTests).Assembly);
        I18nResource contract = resource;

        var formatted = contract.Get("en-US", "key", 7);
        Assert.False(formatted.ResourceNotFound);
        Assert.Equal("key", formatted.Name);
        Assert.Equal("Hello 007", formatted.Value);
        Assert.Equal("Hello {0:D3}", resource.Get("en-US", "key").Value);
        Assert.Throws<FormatException>(() => resource.Get("en-US", "key", Array.Empty<object>()));
    }

    /// <summary>直接调用泛型字典的公开接口时，未命中仍返回原始键名和未命中标记.</summary>
    [Theory]
    [InlineData("en-US", "missing {0}", true)]
    [InlineData("zh-CN", "key", true)]
    [InlineData("en-US", "key", false)]
    public void TypedDictionaryPublicGetPreservesMiss(string language, string name, bool matchingAssembly)
    {
        var resource = new DictionaryResource<LocalizerFormattingTests>(
            CultureInfo.GetCultureInfo("en-US"),
            new Dictionary<string, object> { ["key"] = "Hello {0}" },
            matchingAssembly ? typeof(LocalizerFormattingTests).Assembly : typeof(string).Assembly);
        I18nResource contract = resource;

        foreach (var result in new[] { resource.Get(language, name), contract.Get(language, name, "A") })
        {
            Assert.True(result.ResourceNotFound);
            Assert.Equal(name, result.Name);
            Assert.Equal(name, result.Value);
        }
    }

    /// <summary>同语言字典按顺序查找，保留程序集检查和泛型派生类的重写.</summary>
    [Fact]
    public void TypedLookupContinuesAfterMissAndPreservesOverrides()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("en-US") };
        var assembly = typeof(LocalizerFormattingTests).Assembly;
        var factory = I18nHelper.CreateFactory();
        factory.Add(new DictionaryResource<LocalizerFormattingTests>(context.Culture,
            new Dictionary<string, object> { ["key"] = "wrong assembly" }, typeof(string).Assembly));
        factory.Add(new DictionaryResource<LocalizerFormattingTests>(context.Culture,
            new Dictionary<string, object> { ["other"] = "other" }, assembly));
        factory.Add(new CustomResource<LocalizerFormattingTests>(context.Culture));
        using var provider = new ServiceCollection().BuildServiceProvider();
        var localizer = new I18nStringLocalizer<LocalizerFormattingTests>(context, factory, provider, new LocalizationOptions());

        Assert.Equal("override", localizer["key"].Value);
        Assert.Equal("override A", localizer["key", "A"].Value);
        Assert.Equal("Hello B", localizer["base", "B"].Value);
        Assert.True(localizer["missing"].ResourceNotFound);
    }

    private sealed class CustomResource<T> : DictionaryResource<T>
    {
        public CustomResource(CultureInfo culture)
            : base(culture, new Dictionary<string, object> { ["key"] = "hidden", ["base"] = "Hello {0}" }, typeof(T).Assembly)
        {
        }

        public override LocalizedString Get(string culture, string name)
            => name == "key" ? new(name, "override") : base.Get(culture, name);

        public override LocalizedString Get(string culture, string name, params object[] arguments)
            => name == "key" ? new(name, $"override {arguments[0]}") : base.Get(culture, name, arguments);
    }

    private sealed class CustomResource : DictionaryResource
    {
        public CustomResource(CultureInfo culture)
            : base(culture, new Dictionary<string, object>())
        {
        }

        public override LocalizedString Get(string culture, string name) => new(name, "ordinary");

        public override LocalizedString Get(string culture, string name, params object[] arguments) => new(name, $"formatted {arguments.Length}");
    }

    private sealed class CountingArgument
    {
        public int Calls { get; private set; }

        public override string ToString()
        {
            Calls++;
            return "value";
        }
    }
}
