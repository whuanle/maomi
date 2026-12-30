using Maomi.Core.Tests.Module1;
using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Core.Tests;

/// <summary>验证不同形式的模块依赖声明.</summary>
public class InjectModuleTests
{
    /// <summary>普通特性声明的依赖在入口模块之前初始化.</summary>
    [Fact]
    public void NonGenericDependencyRunsBeforeParent()
    {
        var services = new ServiceCollection();
        var record = new RecordInfo();
        services.AddSingleton(record);

        services.AddModule<Parent>();

        Assert.Equal(new[] { nameof(Leaf), nameof(Parent) }, record.List);
    }

    /// <summary>混用普通、泛型和自定义特性时，每个模块只初始化一次.</summary>
    [Fact]
    public void MixedDeclarationsInitializeSharedDependenciesOnce()
    {
        var services = new ServiceCollection();
        var record = new RecordInfo();
        services.AddSingleton(record);

        services.AddModule<Root>();

        Assert.Equal(new[] { nameof(Leaf), nameof(Parent), nameof(Other), nameof(Root) }, record.List);
    }

    /// <summary>循环依赖可以跨越两种声明方式.</summary>
    [Fact]
    public void MixedDeclarationsDetectCycles()
    {
        var services = new ServiceCollection();
        var error = Assert.Throws<InvalidOperationException>(() => services.AddModule<CycleA>());

        Assert.Contains(nameof(CycleA), error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(CycleB), error.Message, StringComparison.Ordinal);
        Assert.Empty(services);
    }

    /// <summary>在注册服务前指出声明错误的模块及其无效依赖.</summary>
    [Theory]
    [InlineData(typeof(InvalidParent), nameof(String))]
    [InlineData(typeof(InterfaceParent), nameof(IModule))]
    [InlineData(typeof(AbstractParent), nameof(RecordingModule))]
    [InlineData(typeof(OpenGenericParent), "GenericModule")]
    [InlineData(typeof(NullParent), "null")]
    public void InvalidDependencyIdentifiesParentAndTarget(Type parent, string target)
    {
        var services = new ServiceCollection();
        ArgumentNullException.ThrowIfNull(parent);
        var error = Assert.Throws<InvalidOperationException>(() => services.AddModule(parent));

        Assert.Contains(parent.Name, error.Message, StringComparison.Ordinal);
        Assert.Contains(target, error.Message, StringComparison.Ordinal);
        Assert.Empty(services);
    }

    private abstract class RecordingModule(RecordInfo record) : IModule
    {
        public void ConfigureServices(ServiceContext context) => record.Add(GetType().Name);
    }

    private sealed class Leaf(RecordInfo record) : RecordingModule(record) { }

    [InjectModule(typeof(Leaf))]
    private sealed class Parent(RecordInfo record) : RecordingModule(record) { }

    private sealed class Other(RecordInfo record) : RecordingModule(record) { }

    private sealed class IncludeOtherAttribute() : InjectModuleAttribute(typeof(Other)) { }

    [InjectModule<Parent>]
    [InjectModule(typeof(Parent))]
    [InjectModule<Leaf>]
    [IncludeOther]
    private sealed class Root(RecordInfo record) : RecordingModule(record) { }

    [InjectModule(typeof(CycleB))]
    private sealed class CycleA : TestModule { }

    [InjectModule<CycleA>]
    private sealed class CycleB : TestModule { }

    [InjectModule(typeof(string))]
    private sealed class InvalidParent : TestModule { }

    [InjectModule(typeof(IModule))]
    private sealed class InterfaceParent : TestModule { }

    [InjectModule(typeof(RecordingModule))]
    private sealed class AbstractParent : TestModule { }

    private sealed class GenericModule<T> : TestModule { }

    [InjectModule(typeof(GenericModule<>))]
    private sealed class OpenGenericParent : TestModule { }

    [InjectModule(null!)]
    private sealed class NullParent : TestModule { }
}
