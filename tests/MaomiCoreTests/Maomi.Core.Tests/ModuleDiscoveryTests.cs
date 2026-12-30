using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Maomi.Core.Tests;

/// <summary>入口验证和程序集扫描都应按接口的类型身份识别模块.</summary>
public sealed class ModuleDiscoveryTests
{
    /// <summary>同名接口的实现和模块接口本身都不能作为入口.</summary>
    [Theory]
    [InlineData(typeof(ForeignModule))]
    [InlineData(typeof(IModule))]
    public void InvalidEntryIsRejectedBeforeRegistration(Type entry)
    {
        var services = new ServiceCollection();
        Assert.Throws<TypeLoadException>(() => services.AddModule(entry));
        Assert.Empty(services);
    }

    /// <summary>继承 Maomi 模块的类可以同时实现另一个同名接口.</summary>
    [Fact]
    public void InheritedModuleWithTwoNamedInterfacesIsAccepted()
    {
        var services = new ServiceCollection();
        services.AddModule<DerivedModule>();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(DerivedModule));
    }

    /// <summary>扫描时跳过同名接口的实现，仍然只选择第一个有效模块.</summary>
    [Fact]
    public void DiscoverySelectsFirstMaomiModule()
    {
        var assembly = new TestAssembly(typeof(ForeignModule), typeof(DerivedModule), typeof(TestModule));
        Assert.Equal(typeof(DerivedModule), ModuleBuilderParamters.FindModuleFromModule(assembly));
    }

    /// <summary>程序集只有同名接口的实现时，不导入任何模块.</summary>
    [Fact]
    public void DiscoveryIgnoresForeignModules()
    {
        var assembly = new TestAssembly(typeof(ForeignModule));
        Assert.Null(ModuleBuilderParamters.FindModuleFromModule(assembly));
    }

    private static class OtherFramework
    {
        public interface IModule { }
    }

    private sealed class ForeignModule : OtherFramework.IModule { }

    private sealed class DerivedModule : TestModule, OtherFramework.IModule { }

    private sealed class TestAssembly(params Type[] types) : Assembly
    {
        public override Type[] GetTypes() => types;
    }
}
