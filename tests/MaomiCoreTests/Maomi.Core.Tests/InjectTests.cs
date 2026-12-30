using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Core.Tests;

public class TestModule : IModule
{
    public void ConfigureServices(ServiceContext context)
    {
    }
}

[InjectOnTransient]
public class IT
{
}

[InjectOnScoped]
public class ISc
{
}

[InjectOnSingleton]
public class ISi
{
}

[InjectOn]
public class IO
{
}

[InjectOnSingleton(ServiceKey = "first")]
[InjectOnScoped(ServiceKey = "second")]
internal sealed class KeyedService
{
}

public class InjectTests
{
    [Fact]
    public void Inject_lifetime()
    {
        var services = new ServiceCollection();
        services.AddModule<TestModule>();
        Assert.Equal(ServiceLifetime.Transient, Assert.Single(services, x => x.ServiceType == typeof(IT)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, x => x.ServiceType == typeof(ISc)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, x => x.ServiceType == typeof(ISi)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, x => x.ServiceType == typeof(IO)).Lifetime);
        var keyed = Assert.Single(services, x => x.ServiceType == typeof(KeyedService));
        Assert.Equal("first", keyed.ServiceKey);
        Assert.Equal(ServiceLifetime.Singleton, keyed.Lifetime);
    }
}
