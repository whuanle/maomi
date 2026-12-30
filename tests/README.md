# 框架回归测试

从仓库根目录执行。测试使用 .NET 11 SDK，需要安装 .NET 和 ASP.NET Core 8、9、10、11 运行时。指定 `LatestPatch` 可以避免仓库默认的跨大版本滚动设置让旧目标框架在新运行时上运行。

```sh
dotnet test tests/Framework.slnf -c Release -p:RollForward=LatestPatch -p:GeneratePackageOnBuild=false -m:4
```

解决方案筛选器包含以下测试，不包含 EventBus。加上 `--logger trx` 可保存各项目和目标框架的测试结果。

| 范围 | 验证内容 |
| --- | --- |
| Core、MultipleModule、Core.Aot | 模块依赖、同程序集多模块、注册次数、Own、键控服务、作用域隔离和释放 |
| AOT 生成器 | 生成结果和 C# 编译错误、循环依赖、无效依赖及跨程序集注册 |
| I18n、Web.Core | 真实文件编码、键名、分块边界、空值、语言回退、并发请求和资源释放 |
| OpenScale | 循环引用、文档隔离、生产环境可见性、服务器地址及调用方回调 |
| Maomi.Demo.Tests | 通过独立进程启动示例，断言控制台输出、HTTP 响应及 gRPC 状态 |

## 单独验证 Demo

```sh
dotnet test tests/Maomi.Demo.Tests -c Release -p:GeneratePackageOnBuild=false
```

测试项目构建并运行 Demo1.Api、Demo5.Console、Demo5.Api、Demo5.HttpApi、Demo5.GrpcApi、Demo10.Console、Maomi.OpenScale.Basic 和 Maomi.OpenScale.Faces。进程使用各自的构建输出目录，Web 示例使用系统分配的本机回环端口，不需要手动启动服务或连接外部数据库。首次运行要先构建，以便生成示例路径清单。

## Windows x64 上的 NativeAOT 和 WPF

安装 PowerShell 7 和带 Windows SDK 的 Visual Studio C++ 桌面开发工具后执行。

```powershell
pwsh -NoProfile -File tests/Run-WindowsDemoTests.ps1
```

脚本在 `artifacts/native-tests` 下分别发布并运行 .NET 10 和 11 的 NativeAOT 程序，检查模块顺序、服务类型及键控依赖。随后在独立的 STA 进程中加载 Demo5Wpf 的中英文 XAML，往返切换语言并对比 WPF 资源和本地化器的值。此项不启动主窗口，不覆盖界面交互。
