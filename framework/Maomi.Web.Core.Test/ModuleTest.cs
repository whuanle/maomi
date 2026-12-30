using Maomi.I18n;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Maomi.Web.Core.Test;

/// <summary>Web 模块的服务注册测试.</summary>
public class ModuleTest
{
    /// <summary>模块配置后加入的翻译应在请求作用域内可用.</summary>
    [Fact]
    public void WebModuleResolvesTranslationsRegisteredAfterModuleSetup()
    {
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddModule<MaomiWebModule>();
        services.AddI18nResource(factory => factory.Add(new DictionaryResource(
            CultureInfo.GetCultureInfo("zh-CN"), new Dictionary<string, object> { ["name"] = "名称" })));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var localizer = scope.ServiceProvider.GetRequiredService<IStringLocalizer>();
        Assert.Equal("名称", localizer["name"].Value);
    }
}
