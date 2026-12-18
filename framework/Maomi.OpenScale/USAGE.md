# Maomi.OpenScale 使用指南

## 用途与环境

`Maomi.OpenScale` 提供基于 NSwag 的 OpenAPI 文档生成能力：按路由前缀拆分多份文档（机器面）、schema 可达性裁剪保证每份文档自包含、类型映射（long/DateTimeOffset/Guid → 字符串）、统一错误响应注入，以及按环境控制文档暴露策略。项目声明支持 `net8.0`、`net9.0`、`net10.0`、`net11.0`。

```bash
dotnet add package Maomi.OpenScale --version 2.5.0
```

扩展方法位于 `Maomi.OpenScale` 命名空间。需先注册 MVC controller 服务。Maomi.OpenScale 不依赖 Maomi.Core 模块框架，可在任意 ASP.NET Core 应用中直接使用；在 Maomi 模块应用中，可在自己的 `IModule.ConfigureServices` 里调用 `AddOpenScale`。

## 服务注册

```csharp
using Maomi.OpenScale;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddOpenScale(options =>
{
    // 主文档（内部接口），对应 /openapi/v1.json
    options.Title = "My API";
    options.DefaultDocumentName = "v1";

    // 统一错误响应：每个接口补上 400/401/403/409/500 错误定义
    options.ErrorResponseType = typeof(ErrorResponse);

    // 机器面文档：仅包含命中 /api/open 前缀的接口，生产环境继续暴露
    options.Documents.Add(new OpenScaleDocumentOptions
    {
        DocumentName = "open",
        Title = "Open API",
        IncludePathPrefixes = { "/api/open" },
        ExposeInProduction = true
    });
});
```

`AddOpenScale` 的配置委托在注册期立即执行，据此注册一份主文档与若干附加文档：

- **主文档**包含全部接口，但自动排除所有附加文档的 `IncludePathPrefixes`。
- **附加文档（机器面）**仅包含命中自身 `IncludePathPrefixes` 的接口；前缀按完整路径段匹配（`/api/open` 不会误命中 `/api/openx`），可用 `ExcludePathPrefixes` 进一步排除。
- 附加文档的 `DocumentName` 必须唯一且不能与主文档同名，`IncludePathPrefixes` 必须非空。

`OpenScaleOptions` 其余选项：`Version`（文档版本号）、`ServerUrl`（写入文档 servers 的外部地址）、`IncludeLocalServerAddresses`（是否追加本机监听地址，默认开启）、`PruneUnreferencedSchemas`（schema 自包含裁剪，默认开启）、`ConfigureSerializerOptions`（自定义 schema 生成的 System.Text.Json 选项）、`TypeMappers`（默认注册 long→字符串、DateTimeOffset→毫秒时间戳字符串、Guid→uuid）、`OperationProcessors`（全局 operation 处理器）、`ConfigureDocument`（NSwag 设置的最后自定义入口）。

## 启用文档与 UI

```csharp
var app = builder.Build();
app.UseOpenScale();
app.MapControllers();
app.Run();
```

- 文档 JSON：`/openapi/{documentName}.json`。
- 开发环境：全部文档可访问，`/swagger` 提供 UI，下拉可切换各文档。
- 生产环境：仅 `ExposeInProduction` 的附加文档可访问；主文档默认不暴露（如需暴露设置 `ExposeDefaultDocumentInProduction = true`）；其余文档请求返回 404，UI 不注册。

## 文档自包含（客户端生成）

每份文档默认经过 schema 可达性裁剪，`components.schemas` 仅保留本文档接口引用到的定义。这使机器面文档可直接交给 Kiota/OpenAPI Generator 等工具生成客户端，而不会混入内部接口的模型：

```bash
kiota generate -l CSharp -d https://localhost:5000/openapi/open.json -o ./Generated
```

## 自定义扩展

通过 `OpenScaleOptions.OperationProcessors`（全局）或 `OpenScaleDocumentOptions.OperationProcessors`（单文档）可注入 NSwag `IOperationProcessor`；通过 `ConfigureDocument(settings, serviceProvider)` 可直接修改 `AspNetCoreOpenApiDocumentGeneratorSettings`。
