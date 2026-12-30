using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Maomi.Core.Tests;

/// <summary>验证模块构建期间临时容器的所有权和释放时机.</summary>
public sealed class ModuleBuilderDisposalTests
{
    /// <summary>模块及其依赖在扫描完成后才释放，外部传入的实例仍由调用方管理.</summary>
    [Fact]
    public void AddModuleDisposesTemporaryServicesAfterScanning()
    {
        using var log = new BuildLog();
        var services = CreateServices(log);

        services.AddModule<TrackedModule>();

        Assert.True(log.Scanned);
        Assert.Equal(new[] { "module", "dependency" }, log.Disposals);
        using var provider = services.BuildServiceProvider();
        Assert.Same(log, provider.GetRequiredService<BuildLog>());
    }

    /// <summary>直接使用构建器时由调用方决定释放时机，重复释放不会重复清理依赖.</summary>
    [Fact]
    public void DirectBuilderOwnsTemporaryServicesUntilDisposed()
    {
        using var log = new BuildLog();
        using var builder = new ModuleBuilder(CreateServices(log), new ModuleOptions(), typeof(TrackedModule));
        builder.Build();
        Assert.True(log.Scanned);
        Assert.Empty(log.Disposals);

        builder.Dispose();
        builder.Dispose();

        Assert.Equal(new[] { "module", "dependency" }, log.Disposals);
        Assert.Throws<ObjectDisposedException>(() => builder.Build());
    }

    /// <summary>构造模块、配置服务、扫描类型发生异常时仍释放已创建的服务.</summary>
    [Theory]
    [InlineData("constructor")]
    [InlineData("configure")]
    [InlineData("scan")]
    public void AddModuleCleansUpOnFailure(string stage)
    {
        using var log = new BuildLog { FailAt = stage };
        var services = CreateServices(log);

        var error = Assert.Throws<InvalidOperationException>(() => services.AddModule(typeof(TrackedModule)));

        Assert.Same(log.Error, error);
        var expected = stage == "constructor" ? new[] { "dependency" } : new[] { "module", "dependency" };
        Assert.Equal(expected, log.Disposals);
    }

    /// <summary>构建器尚未构造成功时也需要释放配置工厂已解析的依赖.</summary>
    [Fact]
    public void ConfigurationFailureDisposesResolvedDependencies()
    {
        using var log = new BuildLog();
        var services = CreateServices(log);
        services.AddSingleton<IConfiguration>(provider =>
        {
            provider.GetRequiredService<Dependency>();
            throw log.Error;
        });

        var error = Assert.Throws<InvalidOperationException>(() => services.AddModule<TrackedModule>());

        Assert.Same(log.Error, error);
        Assert.Equal(new[] { "dependency" }, log.Disposals);
    }

    private static IServiceCollection CreateServices(BuildLog log)
    {
        return new ServiceCollection().AddSingleton(log).AddSingleton<Dependency>();
    }

    private sealed class BuildLog : IDisposable
    {
        public List<string> Disposals { get; } = new();
        public bool Scanned { get; set; }
        public string? FailAt { get; init; }
        public InvalidOperationException Error { get; } = new("Module initialization failed.");

        public void Check(string stage)
        {
            Assert.Empty(Disposals);
            if (FailAt == stage)
            {
                throw Error;
            }
        }

        public void Dispose() => Disposals.Add("caller");
    }

    private sealed class Dependency(BuildLog log) : IDisposable
    {
        public BuildLog Log => log;
        public void Dispose() => log.Disposals.Add("dependency");
    }

    private sealed class TrackedModule : ModuleCore, IDisposable
    {
        private readonly BuildLog _log;

        public TrackedModule(Dependency dependency)
        {
            _log = dependency.Log;
            _log.Check("constructor");
        }

        public override void ConfigureServices(ServiceContext context) => _log.Check("configure");

        public override void TypeFilter(ServiceContext context, Type type)
        {
            _log.Check("scan");
            _log.Scanned = true;
        }

        public void Dispose() => _log.Disposals.Add("module");
    }
}
