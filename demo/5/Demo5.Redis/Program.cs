using Maomi.I18n;
using Microsoft.Extensions.Localization;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.

        builder.Services.AddControllers();
        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();

        // 注：Maomi.I18n 已移除 Redis 资源提供器，当前版本使用 JSON 目录资源。
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddI18nAspNetCore();
        builder.Services.AddI18nResource(factory =>
        {
            factory.AddJsonDirectory(Path.Combine(AppContext.BaseDirectory, "i18n"));
        });

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseI18n();
        app.Use(async (HttpContext context, RequestDelegate next) =>
        {
            var localizer = context.RequestServices.GetRequiredService<IStringLocalizer>();
            await context.Response.WriteAsync(localizer["你好"]);
            return;
        });

        app.Run();
    }
}
