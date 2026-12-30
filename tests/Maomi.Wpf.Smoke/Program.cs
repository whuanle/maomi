using System.Windows;
using Maomi.I18n;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Maomi.Wpf.Smoke;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var app = new Application();
        var services = new ServiceCollection();
        services.AddI18n("zh-CN");
        services.AddI18nWpf(typeof(Demo5Wpf.App).Assembly.GetName().Name!, "Localization");
        using var root = services.BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WpfI18nContext>();
        var localizer = scope.ServiceProvider.GetRequiredService<IStringLocalizerFactory>().Create("test", "test");
        foreach (var culture in new[] { "zh-CN", "en-US", "zh-CN", "en-US" })
        {
            context.SetLanguage(culture);
            var expected = culture == "en-US" ? "Username" : "用户名";
            var value = localizer["用户名"];
            var xaml = app.FindResource("用户名");
            if (value.ResourceNotFound || value.Value != expected || !expected.Equals(xaml)
                || app.Resources.MergedDictionaries.Count != 1)
            {
                throw new InvalidOperationException($"{culture} expected {expected}, XAML={xaml}, localizer={value.Value}");
            }

            Console.WriteLine($"{culture} {value.Value}");
        }
    }
}
