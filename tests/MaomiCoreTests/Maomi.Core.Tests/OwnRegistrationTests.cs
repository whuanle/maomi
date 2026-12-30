using Maomi.Core.Tests.Module3;
using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Core.Tests;

/// <summary>验证 Own 对自动注册和显式注册的影响.</summary>
public class OwnRegistrationTests
{
    /// <summary>已有服务类型时，Own 为 false 不追加实现类.</summary>
    [Theory]
    [InlineData(typeof(IA), typeof(Service_Interfaces))]
    [InlineData(typeof(ParentService), typeof(Service_OnlyBaseClass))]
    [InlineData(typeof(AnyA), typeof(Service_Any))]
    [InlineData(typeof(SomeB), typeof(Service_Some))]
    public void OwnFalseRegistersOnlySelectedTypes(Type service, Type implementation)
    {
        var services = new ServiceCollection();
        services.AddModule<ServiceModule>();

        Assert.Contains(services, d => d.ServiceType == service && d.ImplementationType == implementation);
        Assert.DoesNotContain(services, d => d.ServiceType == implementation);
    }

    /// <summary>接口与自身是两条独立的 Scoped 注册，各自在作用域内复用.</summary>
    [Fact]
    public void OwnTrueRegistersIndependentScopedServices()
    {
        var services = new ServiceCollection();
        services.AddModule<ServiceModule>();

        var registrations = services.Where(d => !d.IsKeyedService && d.ImplementationType == typeof(UserService)).ToArray();
        Assert.Equal(new[] { typeof(IUserService), typeof(UserService) }, registrations.Select(d => d.ServiceType));
        Assert.All(registrations, d => Assert.Equal(ServiceLifetime.Scoped, d.Lifetime));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var byInterface = scope.ServiceProvider.GetRequiredService<IUserService>();
        var byType = scope.ServiceProvider.GetRequiredService<UserService>();
        Assert.NotSame(byInterface, byType);
        Assert.Same(byInterface, scope.ServiceProvider.GetRequiredService<IUserService>());
        Assert.Same(byType, scope.ServiceProvider.GetRequiredService<UserService>());
    }

    /// <summary>过滤掉所有候选接口后仍可解析实现类.</summary>
    [Fact]
    public void FilteredInterfacesFallBackToSelf()
    {
        var services = new ServiceCollection();
        services.AddModule<ServiceModule>(options => options.FilterServiceTypes.Add(typeof(IScoped)));

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IScoped));
        Assert.Single(services, d => d.ServiceType == typeof(Service_Scoped));
    }

    /// <summary>指定列表可追加自身，已包含自身时不重复追加；空列表与 None 不隐式兜底.</summary>
    [Fact]
    public void ExplicitServicesRespectOwnAndServiceKey()
    {
        var services = new ServiceCollection();
        services.AddModule<ServiceModule>();

        Assert.Single(services, d => d.ServiceType == typeof(IUserService) && Equals(d.ServiceKey, "some"));
        Assert.Single(services, d => d.ServiceType == typeof(KeyedUserService) && Equals(d.ServiceKey, "some"));
        Assert.Single(services, d => d.ServiceType == typeof(ExplicitSelf));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(EmptySome) || d.ServiceType == typeof(Disabled));
    }

    private interface IUserService { }

    [InjectOnScoped(Own = true)]
    private sealed class UserService : IUserService { }

    [InjectOnScoped(InjectScheme.Some, Own = true, ServiceKey = "some", ServiceTypes = new[] { typeof(IUserService) })]
    private sealed class KeyedUserService : IUserService { }

    [InjectOnScoped(InjectScheme.Some, Own = true, ServiceTypes = new[] { typeof(ExplicitSelf) })]
    private sealed class ExplicitSelf { }

    [InjectOnScoped(InjectScheme.Some, Own = false)]
    private sealed class EmptySome { }

    [InjectOnScoped(InjectScheme.None, Own = false)]
    private sealed class Disabled { }
}
