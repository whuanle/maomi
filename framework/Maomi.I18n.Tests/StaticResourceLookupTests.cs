using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Maomi.I18n.Tests;

/// <summary>泛型静态资源查找在不同资源数量和语言下的行为.</summary>
public sealed class StaticResourceLookupTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");

    /// <summary>达到索引阈值前后，资源顺序、语言切换和默认语言回退规则一致.</summary>
    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(128)]
    public void LookupPreservesPriorityAndFallback(int count)
    {
        var context = new I18nContext { Culture = English };
        var factory = I18nHelper.CreateFactory();
        factory.Add(Resource(English, "title", "First {0}"));
        factory.Add(Resource(Chinese, "title", "中文 {0}"));
        factory.Add(Resource(English, "title", "Second {0}"));
        factory.Add(Resource(Chinese, "fallback", "static"));
        AddResources(factory, count - 5);
        factory.Add(Resource(English, "last", "Last"));
        factory.AddServiceType(typeof(DictionaryResource<StaticResourceLookupTests>));
        var resolutions = 0;
        using var services = new ServiceCollection().AddSingleton(_ =>
        {
            resolutions++;
            return Resource(Chinese, "fallback", "service {0}");
        }).BuildServiceProvider();
        var localizer = new I18nStringLocalizer<StaticResourceLookupTests>(context, factory, services, new LocalizationOptions());

        Assert.Equal("First A", localizer["title", "A"].Value);
        Assert.Equal("Last", localizer["last"].Value);
        Assert.Equal(0, resolutions);
        Assert.Equal("service B", localizer["fallback", "B"].Value);
        Assert.Equal(1, resolutions);
        context.Culture = Chinese;
        Assert.Equal("中文 C", localizer["title", "C"].Value);
        Assert.Equal("static", localizer["fallback"].Value);
        Assert.True(localizer["last"].ResourceNotFound);
        context.Culture = English;
        Assert.Equal("First D", localizer["title", "D"].Value);
        Assert.Contains(localizer.GetAllStrings(false), x => x.Value == "中文 {0}");
    }

    /// <summary>首次查询的语言没有对应字典时，后续仍能切换到已有语言.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InitiallyMissingCultureDoesNotHideOtherLanguages(bool singleLanguage)
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("fr-FR") };
        var factory = I18nHelper.CreateFactory();
        AddResources(factory, 32, singleLanguage);
        using var services = new ServiceCollection().BuildServiceProvider();
        var localizer = new I18nStringLocalizer<StaticResourceLookupTests>(context, factory, services, new LocalizationOptions());

        Assert.True(localizer["key30"].ResourceNotFound);
        context.Culture = English;
        Assert.Equal("value30", localizer["key30"].Value);
        context.Culture = CultureInfo.GetCultureInfo("fr-FR");
        Assert.True(localizer["key30"].ResourceNotFound);
    }

    /// <summary>自定义资源可以在同一个本地化器中动态改变支持的语言.</summary>
    [Fact]
    public void CustomResourceCanChangeCultureAfterFirstLookup()
    {
        var context = new I18nContext { Culture = English };
        var factory = I18nHelper.CreateFactory();
        var custom = new DynamicResource<StaticResourceLookupTests> { SupportedCulture = Chinese };
        factory.Add(custom);
        AddResources(factory, 32);
        using var services = new ServiceCollection().BuildServiceProvider();
        var localizer = new I18nStringLocalizer<StaticResourceLookupTests>(context, factory, services, new LocalizationOptions());

        Assert.Equal("value0", localizer["key0"].Value);
        custom.SupportedCulture = English;
        Assert.Equal("custom", localizer["key0"].Value);
        Assert.Equal("custom A", localizer["key0", "A"].Value);
    }

    /// <summary>内置字典也可能使用动态返回语言名称的 CultureInfo 派生类.</summary>
    [Fact]
    public void DictionaryWithCustomCultureKeepsReadingItsName()
    {
        var context = new I18nContext { Culture = English };
        var culture = new DynamicCulture();
        var factory = I18nHelper.CreateFactory();
        factory.Resources.Add(Resource(culture, "key0", "dynamic"));
        AddResources(factory, 32);
        using var services = new ServiceCollection().BuildServiceProvider();
        var localizer = new I18nStringLocalizer<StaticResourceLookupTests>(context, factory, services, new LocalizationOptions());

        Assert.Equal("value0", localizer["key0"].Value);
        culture.CurrentName = English.Name;
        Assert.Equal("dynamic", localizer["key0"].Value);
    }

    /// <summary>并发首次查询可以使用不同语言，查询结果始终与当前调用的语言一致.</summary>
    [Fact]
    public void ConcurrentLookupsRespectCurrentCulture()
    {
        var factory = I18nHelper.CreateFactory();
        AddResources(factory, 32);
        factory.Add(Resource(English, "title", "Hello"));
        factory.Add(Resource(Chinese, "title", "你好"));
        using var services = new ServiceCollection().BuildServiceProvider();
        var localizer = new I18nStringLocalizer<StaticResourceLookupTests>(new I18nContext(), factory, services, new LocalizationOptions());

        Parallel.For(0, 256, i =>
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = i % 2 == 0 ? English : Chinese;
                Assert.Equal(i % 2 == 0 ? "Hello" : "你好", localizer["title"].Value);
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        });
    }

    private static DictionaryResource<StaticResourceLookupTests> Resource(CultureInfo culture, string key, string value)
        => new(culture, new Dictionary<string, object> { [key] = value }, typeof(StaticResourceLookupTests).Assembly);

    private static void AddResources(I18nResourceFactory factory, int count, bool singleLanguage = false)
    {
        for (var i = 0; i < count; i++)
        {
            factory.Add(Resource(singleLanguage || i % 2 == 0 ? English : Chinese, $"key{i}", $"value{i}"));
        }
    }

    private sealed class DynamicCulture() : CultureInfo("zh-CN")
    {
        public string CurrentName { get; set; } = Chinese.Name;

        public override string Name => CurrentName;
    }

    private sealed class DynamicResource<T> : I18nResource<T>
    {
        public required CultureInfo SupportedCulture { get; set; }

        public LocalizedString Get(string culture, string name) => new(name, "custom");

        public LocalizedString Get(string culture, string name, params object[] arguments) => new(name, $"custom {arguments[0]}");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => Array.Empty<LocalizedString>();
    }
}
