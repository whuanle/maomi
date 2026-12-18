using Maomi.OpenScale;
using Maomi.OpenScale.Faces.Models;

namespace Maomi.OpenScale.Faces;

/// <summary>
/// Maomi.OpenScale 机器面拆分示例：主文档 v1（内部接口）+ open（能力开放面，生产环境继续暴露）+ report（报表面，仅开发环境暴露）.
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
			// 主文档：内部接口，自动排除所有附加文档的包含前缀
			options.Title = "Maomi.OpenScale 机器面示例";
			options.ErrorResponseType = typeof(ErrorResponse);

			// 机器面 1：能力开放接口，生产环境继续暴露
			options.Documents.Add(new OpenScaleDocumentOptions
			{
				DocumentName = "open",
				Title = "能力开放接口",
				Description = "供第三方子系统调用的机器面接口，文档自包含。",
				IncludePathPrefixes = { "/api/open" },
				ExposeInProduction = true
			});

			// 机器面 2：报表接口，仅开发环境暴露
			options.Documents.Add(new OpenScaleDocumentOptions
			{
				DocumentName = "report",
				Title = "报表接口",
				IncludePathPrefixes = { "/api/report" }
			});
		});

		var app = builder.Build();

		// /openapi/v1.json、/openapi/open.json、/openapi/report.json + /swagger UI（仅开发环境）
		app.UseOpenScale();

		app.MapControllers();

		app.Run();
	}
}
