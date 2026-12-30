// <copyright file="RegistrationContractTests.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Tests.Contracts;

#pragma warning disable CA1515 // xUnit 2 要求测试类公开。
/// <summary>Core 和 Core.Aot 分别编译、执行相同的注册行为测试.</summary>
public sealed class RegistrationContractTests
{
#pragma warning restore CA1515
    private readonly ServiceCollection _services = new();
    private readonly ModuleLog _log = new();

    /// <summary>每个用例独立构建模块及服务集合.</summary>
    public RegistrationContractTests()
    {
        _services.AddSingleton(_log);
        _services.AddModule<RootModule>();
    }

    /// <summary>菱形依赖中，普通和泛型声明共享同一个叶模块，同一程序集只注册一次.</summary>
    [Fact]
    public void DependenciesRunOnceBeforeTheirParents()
    {
        Assert.Equal(new[] { typeof(LeafModule), typeof(LeftModule), typeof(RightModule), typeof(RootModule) }, _log.Order);
        Assert.Single(_services, d => d.ServiceType == typeof(LeafModule));
        Assert.Single(_services, d => d.ServiceType == typeof(IRequest));
    }

    /// <summary>两个入口的临时容器都应在 AddModule 返回前释放模块实例.</summary>
    [Fact]
    public void AddModuleDisposesTemporaryModuleOnce()
    {
        Assert.Equal(1, _log.LeafDisposals);
    }

    /// <summary>按接口、父类或两者注册时，Own 为 false 不额外注册实现类.</summary>
    [Fact]
    public void AutomaticSchemesSelectOnlyMatchingTypes()
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;

        Assert.IsType<Request>(services.GetRequiredService<IRequest>());
        Assert.Null(services.GetService<RequestBase>());
        Assert.Null(services.GetService<Request>());

        Assert.IsType<BaseOnly>(services.GetRequiredService<BaseContract>());
        Assert.Null(services.GetService<IExcluded>());
        Assert.Null(services.GetService<BaseOnly>());

        Assert.IsType<AnyService>(services.GetRequiredService<IAny>());
        Assert.IsType<AnyService>(services.GetRequiredService<AnyBase>());
        Assert.Null(services.GetService<AnyService>());
    }

    /// <summary>Some 只添加指定类型及 Own 要求的自身，None 不隐式注册.</summary>
    [Fact]
    public void ExplicitSchemesRespectOwn()
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;

        Assert.IsType<Selected>(services.GetRequiredService<ISelected>());
        Assert.Null(services.GetService<Selected>());
        Assert.IsType<SelectedWithSelf>(services.GetRequiredService<ISelectedWithSelf>());
        Assert.Single(services.GetServices<SelectedWithSelf>());
        Assert.Null(services.GetService<IExcluded>());
        Assert.Null(services.GetService<Disabled>());
        Assert.Single(services.GetServices<SelfOnly>());
    }

    /// <summary>接口和自身独立注册，各自在当前作用域内复用.</summary>
    [Fact]
    public void OwnCreatesIndependentScopedRegistrations()
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var byInterface = Assert.IsType<Owned>(Assert.Single(services.GetServices<IOwned>()));
        var bySelf = Assert.Single(services.GetServices<Owned>());
        Assert.NotSame(byInterface, bySelf);
        Assert.Same(byInterface, services.GetRequiredService<IOwned>());
        Assert.Same(bySelf, services.GetRequiredService<Owned>());
    }

    /// <summary>默认过滤接口不能单独解析，全部被过滤时回退到自身.</summary>
    [Fact]
    public void FrameworkInterfacesAreFilteredBeforeSelfFallback()
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        Assert.Null(services.GetService<IDisposable>());
        Assert.Null(services.GetService<ICloneable>());
        Assert.Null(services.GetService<IComparable>());
        Assert.Null(services.GetService<object>());
        Assert.Single(services.GetServices<Filtered>());
    }

    /// <summary>对照服务描述及同一作用域、不同作用域中的实例身份.</summary>
    [Theory]
    [InlineData(typeof(IRequest), ServiceLifetime.Scoped)]
    [InlineData(typeof(Clock), ServiceLifetime.Singleton)]
    [InlineData(typeof(Operation), ServiceLifetime.Transient)]
    [InlineData(typeof(ExplicitScoped), ServiceLifetime.Scoped)]
    [InlineData(typeof(ExplicitSingleton), ServiceLifetime.Singleton)]
    [InlineData(typeof(ExplicitTransient), ServiceLifetime.Transient)]
    [InlineData(typeof(NamedSingleton), ServiceLifetime.Singleton)]
    [InlineData(typeof(NamedTransient), ServiceLifetime.Transient)]
    public void LifetimeControlsInstanceReuse(Type serviceType, ServiceLifetime lifetime)
    {
        var descriptor = Assert.Single(_services, d => d.ServiceType == serviceType);
        using var provider = _services.BuildServiceProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var instance = first.ServiceProvider.GetRequiredService(serviceType);
        var sameScope = first.ServiceProvider.GetRequiredService(serviceType);
        var otherScope = second.ServiceProvider.GetRequiredService(serviceType);
        var expected = (lifetime, SameScope: lifetime != ServiceLifetime.Transient, OtherScope: lifetime == ServiceLifetime.Singleton);
        var actual = (descriptor.Lifetime, SameScope: ReferenceEquals(instance, sameScope), OtherScope: ReferenceEquals(instance, otherScope));
        Assert.Equal(expected, actual);
    }

    /// <summary>构造函数能同时注入普通服务和指定键的服务.</summary>
    [Fact]
    public void ConstructorResolvesScopedAndKeyedDependencies()
    {
        using var provider = _services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var consumer = services.GetRequiredService<Consumer>();
        Assert.Same(services.GetRequiredService<IRequest>(), consumer.Request);
        Assert.Same(services.GetRequiredKeyedService<IStore>("write"), consumer.Store);
        Assert.IsType<WriteStore>(consumer.Store);
        Assert.IsType<ReadStore>(services.GetRequiredKeyedService<IStore>("read"));
        Assert.Null(services.GetKeyedService<IStore>("missing"));
        Assert.Null(services.GetService<IStore>());
    }

    /// <summary>键控接口和自身注册独立，作用域结束后各释放一次.</summary>
    [Fact]
    public async Task KeyedOwnRegistrationsAreDisposedByTheirScope()
    {
        await using var provider = _services.BuildServiceProvider(validateScopes: true);
        Assert.Null(provider.GetService<ILease>());
        Assert.Null(provider.GetService<Lease>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredKeyedService<ILease>("lease"));

        Lease byContract;
        Lease bySelf;
        await using (var scope = provider.CreateAsyncScope())
        {
            var services = scope.ServiceProvider;
            byContract = Assert.IsType<Lease>(services.GetRequiredKeyedService<ILease>("lease"));
            bySelf = services.GetRequiredKeyedService<Lease>("lease");
            Assert.NotSame(byContract, bySelf);
            Assert.Same(byContract, services.GetRequiredKeyedService<ILease>("lease"));
            Assert.Same(bySelf, services.GetRequiredKeyedService<Lease>("lease"));
            Assert.Equal(0, byContract.Disposals);
            Assert.Equal(0, bySelf.Disposals);
        }

        Assert.Equal(1, byContract.Disposals);
        Assert.Equal(1, bySelf.Disposals);
    }

    /// <summary>并发作用域各自解析请求服务，键控单例仅在同一容器内共享.</summary>
    [Fact]
    public async Task ConcurrentScopesDoNotLeakAcrossProviders()
    {
        using var first = _services.BuildServiceProvider(validateScopes: true);
        using var second = _services.BuildServiceProvider(validateScopes: true);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Enumerable.Range(0, 32).Select(async i =>
        {
            using var scope = (i % 2 == 0 ? first : second).CreateScope();
            await gate.Task;
            var consumer = scope.ServiceProvider.GetRequiredService<Consumer>();
            Assert.Same(consumer.Request, scope.ServiceProvider.GetRequiredService<IRequest>());
            return consumer;
        }).ToArray();

        gate.SetResult();
        var consumers = await Task.WhenAll(pending);
        Assert.Equal(consumers.Length, consumers.Select(x => x.Request).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.NotSame(consumers[0].Store, consumers[1].Store);
        for (int i = 0; i < consumers.Length; i++)
        {
            Assert.Same(consumers[i % 2].Store, consumers[i].Store);
        }
    }
}

// 使用独立的模块和服务类型，避免与两个测试程序集各自的用例冲突。
#pragma warning disable CA1812 // 这些测试类型由反射或源生成器发现，并由容器激活。
internal sealed class ModuleLog
{
    public List<Type> Order { get; } = new();

    public int LeafDisposals { get; set; }
}

internal sealed class LeafModule(ModuleLog log) : IModule, IDisposable
{
    public void ConfigureServices(ServiceContext context) => log.Order.Add(typeof(LeafModule));

    public void Dispose() => log.LeafDisposals++;
}

[InjectModule<LeafModule>]
internal sealed class LeftModule(ModuleLog log) : IModule
{
    public void ConfigureServices(ServiceContext context) => log.Order.Add(typeof(LeftModule));
}

[InjectModule(typeof(LeafModule))]
internal sealed class RightModule(ModuleLog log) : IModule
{
    public void ConfigureServices(ServiceContext context) => log.Order.Add(typeof(RightModule));
}

[InjectModule(typeof(LeftModule))]
[InjectModule<RightModule>]
internal sealed class RootModule(ModuleLog log) : IModule
{
    public void ConfigureServices(ServiceContext context) => log.Order.Add(typeof(RootModule));
}

internal interface IRequest { }
internal interface IExcluded { }
internal interface IAny { }
internal interface ISelected { }
internal interface ISelectedWithSelf { }
internal interface IOwned { }
internal interface IStore { }
internal interface ILease { }
internal abstract class RequestBase { }
internal abstract class BaseContract { }
internal abstract class AnyBase { }

[InjectOnScoped]
internal sealed class Request : RequestBase, IRequest { }

[InjectOnScoped(InjectScheme.OnlyBaseClass)]
internal sealed class BaseOnly : BaseContract, IExcluded { }

[InjectOnScoped(InjectScheme.Any, Own = false)]
internal sealed class AnyService : AnyBase, IAny { }

[InjectOnScoped(InjectScheme.Some, ServiceTypes = new[] { typeof(ISelected) })]
internal sealed class Selected : ISelected, IExcluded { }

[InjectOnScoped(InjectScheme.Some, Own = true, ServiceTypes = new[] { typeof(ISelectedWithSelf) })]
internal sealed class SelectedWithSelf : ISelectedWithSelf, IExcluded { }

[InjectOnScoped(InjectScheme.None)]
internal sealed class Disabled : IExcluded { }

[InjectOnScoped(InjectScheme.None, Own = true)]
internal sealed class SelfOnly : IExcluded { }

[InjectOnScoped(Own = true)]
internal sealed class Owned : IOwned { }

[InjectOnScoped]
internal sealed class Filtered : IDisposable, ICloneable, IComparable
{
    public void Dispose() { }
    public object Clone() => new Filtered();
    public int CompareTo(object? obj) => 0;
}

[InjectOnSingleton]
internal sealed class Clock { }

[InjectOnTransient]
internal sealed class Operation { }

[InjectOn(ServiceLifetime.Scoped)]
internal sealed class ExplicitScoped { }

[InjectOn(ServiceLifetime.Singleton)]
internal sealed class ExplicitSingleton { }

[InjectOn(ServiceLifetime.Transient)]
internal sealed class ExplicitTransient { }

[InjectOn(Lifetime = ServiceLifetime.Singleton)]
internal sealed class NamedSingleton { }

[InjectOn(Lifetime = ServiceLifetime.Transient)]
internal sealed class NamedTransient { }

[InjectOnSingleton(ServiceKey = "read")]
internal sealed class ReadStore : IStore { }

[InjectOnSingleton(ServiceKey = "write")]
internal sealed class WriteStore : IStore { }

[InjectOnScoped(ServiceKey = "lease", Own = true)]
internal sealed class Lease : ILease, IAsyncDisposable
{
    public int Disposals { get; private set; }

    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}

[InjectOnScoped]
internal sealed class Consumer(IRequest request, [FromKeyedServices("write")] IStore store)
{
    public IRequest Request { get; } = request;
    public IStore Store { get; } = store;
}
#pragma warning restore CA1812
