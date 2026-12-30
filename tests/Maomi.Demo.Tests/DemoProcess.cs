using System.Diagnostics;
using System.Text;

namespace Maomi.Demo.Tests;

/// <summary>在示例自己的输出目录运行，使用系统分配的回环端口，测试结束后回收进程。</summary>
internal static class DemoProcess
{
    public static Task<string> ConsoleAsync(string name) => RunAsync(name, "Production", null);

    public static Task WebAsync(string name, Func<HttpClient, Task> test, string environment = "Production")
        => RunAsync(name, environment, test);

    private static async Task<string> RunAsync(string name, string environment, Func<HttpClient, Task>? test)
    {
        var manifest = Path.Combine(AppContext.BaseDirectory, "demo-paths.txt");
        var paths = await File.ReadAllLinesAsync(manifest);
        var dll = paths.Single(path => Path.GetFileNameWithoutExtension(path) == name);
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(dll)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            ArgumentList = { dll }
        };
        start.Environment["DOTNET_ENVIRONMENT"] = environment;
        start.Environment["ASPNETCORE_ENVIRONMENT"] = environment;
        if (test != null)
        {
            // Demo5.Api 在 Run 中指定了固定端口，Kestrel 端点配置具有更高优先级。
            start.ArgumentList.Add("--Kestrel:Endpoints:Test:Url=http://127.0.0.1:0");
            start.ArgumentList.Add("--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information");
            start.ArgumentList.Add("--Logging:Console:FormatterName=simple");
        }

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = new StringBuilder();
        Task drain = Task.CompletedTask;
        try
        {
            using var startup = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            while (await process.StandardOutput.ReadLineAsync(startup.Token) is { } line)
            {
                output.AppendLine(line);
                const string prefix = "Now listening on: ";
                int index = line.IndexOf(prefix, StringComparison.Ordinal);
                if (test == null || index < 0)
                {
                    continue;
                }

                var address = new Uri(line[(index + prefix.Length)..].Trim());
                if (!address.IsLoopback || address.Port == 0)
                {
                    throw new InvalidOperationException($"Unexpected address: {address}");
                }

                // 验证请求期间也要读取日志，避免子进程的输出管道被写满。
                drain = process.StandardOutput.ReadToEndAsync();
                using var handler = new HttpClientHandler { UseProxy = false, UseCookies = false, CheckCertificateRevocationList = true };
                using var client = new HttpClient(handler, disposeHandler: false)
                {
                    BaseAddress = address,
                    Timeout = TimeSpan.FromSeconds(20)
                };
                await test(client);
                return string.Empty;
            }

            await process.WaitForExitAsync(startup.Token);
            if (test != null || process.ExitCode != 0)
            {
                throw new InvalidOperationException($"{name} exited with code {process.ExitCode}.\n{output}\n{await errors}");
            }

            return output.ToString();
        }
        catch (OperationCanceledException ex) when (!process.HasExited)
        {
            throw new TimeoutException($"{name} timed out.\n{output}", ex);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await Task.WhenAll(process.WaitForExitAsync(), errors, drain).WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
