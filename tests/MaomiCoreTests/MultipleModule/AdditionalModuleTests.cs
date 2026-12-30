using Maomi;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace MultipleModule;

/// <summary>同一程序集中的多个模块独立配置，共用一次服务扫描.</summary>
public sealed class AdditionalModuleTests
{
    /// <summary>保留特性依赖的顺序，并在入口配置之前执行选入模块和它们的依赖.</summary>
    [Fact]
    public void SelectedModulesConfigureOnceBeforeTheEntry()
    {
        var services = new ServiceCollection();
        var order = new List<Type>();
        services.AddSingleton(order);
        services.AddModule<Entry>(options =>
        {
            options.AddModule<Orders>().AddModule<Users>();
            options.AddModule<Orders>().AddModule<Shared>().AddModule<Entry>();
        });

        Assert.Equal(new[] { typeof(Defaults), typeof(Shared), typeof(Orders), typeof(Users), typeof(Entry) }, order);
        Assert.Single(services, d => d.ServiceType == typeof(Shared));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(ModuleC));
        Assert.Single(services, d => d.ServiceType == typeof(IExample));
    }

    /// <summary>重复选入、特性依赖及额外程序集导入重叠时，各程序集只扫描一次.</summary>
    [Fact]
    public void OverlappingSelectionsScanEachAssemblyOnce()
    {
        var services = new ServiceCollection();
        var options = new ModuleOptions();
        options.AddModule<ModuleC>().AddModule<ModuleA>().AddModule<ModuleC>();
        options.AddModule<ModuleAssembly.ModuleDll>();
        options.CustomAssembies.Add(typeof(ModuleAssembly.ModuleDll).Assembly);
        var parameters = new ModuleBuilderParamters(options, typeof(ModuleAssembly.ModuleDll));
        using var builder = new ModuleBuilder_TotalCount(services, parameters);
        builder.Build();

        Assert.Equal(4, builder.InitializedModules.Count);
        Assert.Equal(2, builder.AssemblyScanTotalCount.Count);
        Assert.All(builder.AssemblyScanTotalCount.Values, count => Assert.Equal(1, count));
        Assert.Equal(1, builder.ServiceProvider.GetRequiredService<ModuleA>().InitCount);
        Assert.Equal(1, builder.ServiceProvider.GetRequiredService<ModuleB>().InitCount);
        var filter = builder.ServiceProvider.GetRequiredService<ModuleC>();
        Assert.Equal(1, filter.InitCount);
        Assert.True(filter.FilterCount > 0);
        Assert.Single(services, d => d.ServiceType == typeof(IExample));
    }

    /// <summary>配置依赖形成环时，在注册任何服务前报告错误.</summary>
    [Fact]
    public void SelectedModuleCannotDependOnItsEntry()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddModule<ModuleB>(options => options.AddModule<ModuleA>()));
        Assert.Empty(services);
    }

    /// <summary>同一个没有模块的程序集被重复添加时，只枚举一次类型.</summary>
    [Fact]
    public void RepeatedEmptyAssemblyIsInspectedOnce()
    {
        var assembly = new CountingAssembly();
        var options = new ModuleOptions();
        options.CustomAssembies.Add(assembly);
        options.CustomAssembies.Add(assembly);
        var parameters = new ModuleBuilderParamters(options, typeof(ModuleB));

        Assert.Empty(parameters.CustomModuleTypes);
        Assert.Equal(1, assembly.Reads);
    }

    /// <summary>普通程序集复用发现结果，动态程序集保留扫描时新增的服务.</summary>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void DiscoveryAndServiceScanReadTypesOnlyAsNeeded(bool dynamicAssembly, int expectedReads)
    {
        var assembly = new CountingAssembly
        {
            Dynamic = dynamicAssembly,
            Types = dynamicAssembly ? new[] { typeof(ModuleB) } : new[] { typeof(ModuleB), typeof(Example) }
        };
        var options = new ModuleOptions();
        options.CustomAssembies.Add(assembly);
        var services = new ServiceCollection();
        using var builder = new ScanProbe(services, options);

        if (dynamicAssembly)
        {
            assembly.Types = new[] { typeof(ModuleB), typeof(Example) };
        }

        builder.Scan(assembly);
        Assert.Equal(expectedReads, assembly.Reads);
        Assert.Single(services, d => d.ServiceType == typeof(IExample));
    }

    private sealed class ScanProbe(IServiceCollection services, ModuleOptions options)
        : ModuleBuilder(services, options, typeof(ModuleB))
    {
        public void Scan(Assembly assembly) => ScanServiceFromAssembly(assembly);
    }

    private sealed class CountingAssembly : Assembly
    {
        public int Reads { get; private set; }
        public bool Dynamic { get; init; }
        public override bool IsDynamic => Dynamic;
        public Type[] Types { get; set; } = Type.EmptyTypes;

        public override Type[] GetTypes()
        {
            Reads++;
            return Types;
        }
    }

    private abstract class RecordedModule(List<Type> order) : IModule
    {
        public void ConfigureServices(ServiceContext context) => order.Add(GetType());
    }

    private sealed class Defaults(List<Type> order) : RecordedModule(order) { }
    private sealed class Shared(List<Type> order) : RecordedModule(order) { }

    [InjectModule<Shared>]
    private sealed class Orders(List<Type> order) : RecordedModule(order) { }

    [InjectModule(typeof(Shared))]
    private sealed class Users(List<Type> order) : RecordedModule(order) { }

    [InjectModule<Defaults>]
    private sealed class Entry(List<Type> order) : RecordedModule(order) { }

    private interface IExample { }

    [InjectOnScoped]
    private sealed class Example : IExample { }
}
