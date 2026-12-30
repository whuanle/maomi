# Maomi.Core 使用指南

## 用途与环境

`Maomi.Core` 提供模块依赖发现、模块化服务配置以及基于特性的程序集服务注册。支持 `net8.0`、`net9.0`、`net10.0`、`net11.0`。

```bash
dotnet add package Maomi.Core --version 2.6.0
```

包依赖 `Microsoft.Extensions.DependencyInjection` 和 `Microsoft.Extensions.Configuration.Abstractions`。应用需先准备 `IServiceCollection`；模块的 `ServiceContext` 可访问 `Services`、`Configuration` 和已识别的 `Modules`。

## 定义并注册模块

入口和依赖模块实现 `IModule.ConfigureServices`。用 `[InjectModule<T>]` 声明依赖，并在应用构建容器之前注册入口模块：

```csharp
using Maomi;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddModule<AppModule>();
using var provider = services.BuildServiceProvider();

public interface IClock { DateTimeOffset Now { get; } }

[InjectOnScoped]
public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}

[InjectModule<ClockModule>]
public sealed class AppModule : IModule
{
    public void ConfigureServices(ServiceContext context) { }
}

public sealed class ClockModule : IModule
{
    public void ConfigureServices(ServiceContext context) { }
}
```

`AddModule<TModule>()` 从入口模块递归发现 `[InjectModule]` 依赖，并扫描这些模块所在程序集。也可用 `services.AddModule(typeof(AppModule))` 注册入口。模块依赖环会抛出 `InvalidOperationException`。

## 同一程序集拆分多个模块

例如把订单注册和用户配置分别放进 `OrderModule` 和 `UserModule`，在同一次入口注册中选择需要的模块。以下写法替换上例的 `services.AddModule<AppModule>()`。

```csharp
services.AddModule<AppModule>(options =>
{
    options.AddModule<OrderModule>();
    if (enableUsers)
    {
        options.AddModule<UserModule>();
    }
});
```

入口先加载特性声明的依赖，再按配置顺序加载显式选入的模块，最后执行入口的 `ConfigureServices`。如果订单和用户模块都用 `[InjectModule<DataModule>]` 声明数据模块，`DataModule` 会先于两者执行，且只执行一次。

一次入口注册中，每个模块只初始化一次，每个程序集只扫描一次服务。未选入且没有被依赖的模块不会执行 `ConfigureServices`。同一程序集中的 `[InjectOn]` 服务仍会参与扫描。若某项服务只能在启用用户模块时注册，请放在 `UserModule.ConfigureServices` 中手动注册，并移除该服务的自动注册特性。

原有的 `options.CustomAssembies.Add(assembly)` 仍从每个额外程序集选取第一个模块。已按类型选入所需模块时，无需再将该程序集加入 `CustomAssembies`。

## 自动注册服务

扫描仅处理带有 `InjectOnAttribute` 的具体类。默认 `InjectOn` 生命周期是 Scoped，注册模式为 `OnlyInterfaces`；`InjectOnScoped`、`InjectOnSingleton`、`InjectOnTransient` 分别选择对应生命周期。`InjectScheme` 可选 `OnlyInterfaces`、`OnlyBaseClass`、`Any`、`Some`、`None`。

`OnlyInterfaces`、`OnlyBaseClass` 和 `Any` 按模式注册接口、父类或两者。找不到可用候选类型时注册实现类自身。`Own = true` 会额外独立注册实现类，接口和实现类各自管理实例。

`Some` 注册 `ServiceTypes` 列出的类型。设置 `Own = true` 时，如果列表中没有实现类，还会追加实现类自身。`None` 默认不注册任何服务，只有 `Own = true` 时才注册实现类。

```csharp
public interface ICacheService { }

[InjectOnSingleton(InjectScheme.Any, Own = true)]
public sealed class CacheService : ICacheService { }
```

`InjectOnAttribute` 还支持 `ServiceKey`；筛选接口类型可在 `ModuleOptions.FilterServiceTypes` 配置。带属性的服务由其所在模块程序集或依赖模块程序集扫描注册。

## 生命周期与顺序

- 先实例化依赖模块，再实例化入口模块；随后扫描模块树中的程序集并注册服务。因此模块的 `ConfigureServices` 按依赖优先顺序执行，但此时尚未完成特性服务扫描。
- 模块实现本身由框架注册为 Singleton。模块构造函数不要依赖同一轮稍后扫描出来的服务；应在 `ConfigureServices` 中向 `context.Services` 注册框架服务。
- 在调用 `BuildServiceProvider()` / `builder.Build()` 前调用 `AddModule`，避免框架内部提前构建的 provider 与应用最终 provider 混用。
- 两个入口重载都接受 `ModuleOptions` 配置。模块配置和扫描结束后，框架会释放临时容器，运行时使用的服务应从正式容器解析。

## 常见问题

- 入口模块必须实现 `IModule`，否则注册时会抛出 `TypeLoadException`。
- 类没有 `InjectOn` 特性，或它的程序集不在模块依赖树中时，不会自动注册。
- Scoped 服务不要标为 Singleton；使用键控服务时，消费端也必须按对应 key 解析。
- 扫描范围包含入口、模块依赖、显式选入的模块所在的程序集，以及通过 `CustomAssembies` 发现模块的程序集。
