using AutoFixture;
using AutoFixture.AutoMoq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using System.Globalization;

namespace Maomi.I18n.Tests;

public class I18nStringLocalizerTests
{
    private readonly Mock<IServiceProvider> _serviceProviderMock;
    private readonly Mock<I18nContext> _contextMock;
    private readonly Mock<I18nResourceFactory> _resourceFactoryMock;
    private readonly Mock<LocalizationOptions> _localizationOptionsMock;
    private readonly I18nStringLocalizer _localizer;

    public I18nStringLocalizerTests()
    {
        var fixture = new AutoFixture.Fixture();
        fixture.Customize(new AutoMoqCustomization());

        _serviceProviderMock = fixture.Freeze<Mock<IServiceProvider>>();
        _contextMock = fixture.Freeze<Mock<I18nContext>>();
        _resourceFactoryMock = fixture.Freeze<Mock<I18nResourceFactory>>();
        _localizationOptionsMock = fixture.Freeze<Mock<LocalizationOptions>>();

        _localizer = new I18nStringLocalizer(
            _contextMock.Object,
            _resourceFactoryMock.Object,
            _serviceProviderMock.Object,
            _localizationOptionsMock.Object
        );
    }

    [Theory]
    [InlineData("TestString", "测试字符串", "zh-CN")]
    [InlineData("TestString", "Test String", "en-US")]
    [InlineData("TestString", "Prueba de cadena", "es-ES")]
    public void Indexer_ReturnsLocalizedString_ForMultipleCultures(string name, string expectedValue, string culture)
    {
        var localizedString = new LocalizedString(name, expectedValue, false);

        _resourceFactoryMock.Setup(r => r.Resources).Returns(new List<I18nResource>()
        {
            new DictionaryResource(new CultureInfo(culture), new Dictionary<string, object> { { name, expectedValue } })
        });
        _contextMock.Setup(c => c.Culture).Returns(new CultureInfo(culture));

        var result = _localizer[name];

        Assert.Equal(localizedString.ToString(), result.ToString());
    }

    /// <summary>普通查询和格式化查询未命中时都只访问一次匹配的资源.</summary>
    [Fact]
    public void MissingKeyProbesEachMatchingResourceOncePerLookup()
    {
        var culture = CultureInfo.GetCultureInfo("zh-CN");
        var resource = new Mock<I18nResource>();
        resource.SetupGet(r => r.SupportedCulture).Returns(culture);
        resource.Setup(r => r.Get("zh-CN", "missing")).Returns(new LocalizedString("missing", "missing", true));
        _resourceFactoryMock.SetupGet(f => f.Resources).Returns(new[] { resource.Object });
        _resourceFactoryMock.SetupGet(f => f.ServiceResources).Returns(Array.Empty<Type>());
        _contextMock.SetupGet(c => c.Culture).Returns(culture);

        Assert.True(_localizer["missing"].ResourceNotFound);
        Assert.True(_localizer["missing {0}", "value"].ResourceNotFound);
        resource.Verify(r => r.Get("zh-CN", "missing"), Times.Once);
        resource.Verify(r => r.Get("zh-CN", "missing {0}", It.IsAny<object[]>()), Times.Once);
    }

    /// <summary>泛型查找保留静态资源优先级，并在切换语言后按当前上下文取值.</summary>
    [Fact]
    public void TypedLookupPreservesStaticPriorityAndFormattedServiceFallback()
    {
        var context = new I18nContext { Culture = CultureInfo.GetCultureInfo("en-US") };
        var factory = I18nHelper.CreateFactory();
        var type = typeof(I18nStringLocalizerTests);
        factory.Add(new DictionaryResource<I18nStringLocalizerTests>(
            context.Culture, new Dictionary<string, object> { ["key"] = "Hello {0}" }, type.Assembly));
        var fallback = new DictionaryResource<I18nStringLocalizerTests>(
            CultureInfo.GetCultureInfo("zh-CN"), new Dictionary<string, object> { ["key"] = "你好 {0}", ["other"] = "早安 {0}" }, type.Assembly);
        factory.AddServiceType(fallback.GetType());
        using var services = new ServiceCollection().AddSingleton(fallback).BuildServiceProvider();
        var localizer = new I18nStringLocalizer<I18nStringLocalizerTests>(context, factory, services, new LocalizationOptions());

        Assert.Equal("Hello A", localizer["key", "A"].Value);
        Assert.Equal("早安 B", localizer["other", "B"].Value);
        context.Culture = fallback.SupportedCulture;
        Assert.Equal("你好 C", localizer["key", "C"].Value);
        var missing = localizer["missing {0}", "D"];
        Assert.True(missing.ResourceNotFound);
        Assert.Equal("missing D", missing.Value);
    }

    [Fact]
    public void GetAllStrings_ReturnsAllLocalizedStrings()
    {
        var localizedString = new LocalizedString("TestString", "测试字符串", false);
        var resourceMock = new Mock<I18nResource>();
        resourceMock.Setup(r => r.GetAllStrings(It.IsAny<bool>())).Returns(new List<LocalizedString> { localizedString });
        _resourceFactoryMock.Setup(r => r.Resources).Returns(new List<I18nResource> { resourceMock.Object });

        var result = _localizer.GetAllStrings(false);

        Assert.Contains(localizedString, result);
    }
}

public static class I18NStringLocalizerHelper
{
    public static void SetupFind(LocalizedString localizedString)
    {
    }
}
