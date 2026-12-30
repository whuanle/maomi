using Maomi.Core.Tests.Module1;
using Maomi.Core.Tests.Module2;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Core.Tests;

// 循环依赖模块
// 自动依赖注入
public class ModuleTest
{
    /// <summary>泛型入口只执行一次配置委托.</summary>
    [Fact]
    public void GenericAddModuleInvokesOptionsOnce()
    {
        var services = new ServiceCollection();
        var calls = 0;

        services.AddModule<TestModule>(_ => calls++);

        Assert.Equal(1, calls);
    }

    /// <summary>过滤一个接口时，同一实现的其他接口仍可解析.</summary>
    [Fact]
    public void GenericAddModuleAppliesServiceTypeFilter()
    {
        var services = new ServiceCollection();
        services.AddModule<TestModule>(options => options.FilterServiceTypes.Add(typeof(IA)));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<IA>());
        Assert.IsType<MyService>(scope.ServiceProvider.GetRequiredService<IB>());
    }

    // 正常复杂的模块和依赖注入
    [Fact]
    public void Check_Module_Inject()
    {
        var ioc = new ServiceCollection();
        var congiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        ioc.AddScoped<IConfiguration>(s => congiguration);
        ioc.AddSingleton<IHostService, HostService>();
        RecordInfo recordInfo = new RecordInfo();
        ioc.AddSingleton(recordInfo);

        ioc.AddModule<DModule>();
        var list = recordInfo.List;
        Assert.Equal(typeof(AModule).Name, list[0]);
        Assert.Equal(typeof(BModule).Name, list[1]);
        Assert.Equal(typeof(CModule).Name, list[2]);
        Assert.Equal(typeof(DModule).Name, list[3]);

        var services = ioc.BuildServiceProvider();
        var s1 = services.GetService<ParentService>();
        Assert.Null(s1);
        var sa = services.GetRequiredService<IA>();
        var sb = services.GetRequiredService<IB>();
        var sc = services.GetRequiredService<IC>();
        Assert.NotNull(sa);
        Assert.NotNull(sb);
        Assert.NotNull(sc);
    }

    // 循环依赖模块检测
    [Fact]
    public void Check_Loop_Dependency_Module()
    {
        var ioc = new ServiceCollection();
        var error = Assert.Throws<InvalidOperationException>(() => ioc.AddModule<ALoopModule>());
        Assert.Contains(nameof(ALoopModule), error.Message, StringComparison.Ordinal);
    }
}
