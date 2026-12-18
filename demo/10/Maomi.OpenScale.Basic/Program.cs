using Maomi.OpenScale;
using Maomi.OpenScale.Basic.Models;

namespace Maomi.OpenScale.Basic;

/// <summary>
/// Maomi.OpenScale 基础用法：单文档 + 统一错误响应 + 类型映射（long/DateTimeOffset/Guid）+ swagger UI.
/// </summary>
public class Program
{
	public static void Main(string[] args)
	{
		var builder = WebApplication.CreateBuilder(args);

		builder.Services.AddControllers();
		builder.Services.AddEndpointsApiExplorer();

		builder.Services.AddOpenScale(options =>
		{
			options.Title = "Maomi.OpenScale 基础示例";
			options.Description = "演示 Maomi.OpenScale 默认文档、类型映射与统一错误响应。";
			options.Version = "v1";

			// 统一错误响应：每个接口都会补上 400/401/403/409/500 的错误定义
			options.ErrorResponseType = typeof(ErrorResponse);

			// 文档 servers 写入外部服务地址（本机监听地址默认也会写入）
			options.ServerUrl = "https://api.example.com";
		});

		var app = builder.Build();

		// 文档 JSON 在 /openapi/v1.json，UI 在 /swagger（仅开发环境）
		app.UseOpenScale();

		app.MapControllers();

		app.Run();
	}
}
