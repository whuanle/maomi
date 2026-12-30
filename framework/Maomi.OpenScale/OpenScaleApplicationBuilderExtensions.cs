// <copyright file="OpenScaleApplicationBuilderExtensions.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSwag;
using NSwag.AspNetCore;

namespace Maomi.OpenScale;

/// <summary>
/// Maomi.OpenScale 中间件扩展.
/// </summary>
public static class OpenScaleApplicationBuilderExtensions
{
    /// <summary>
    /// 启用 Maomi.OpenScale 文档中间件：文档 JSON 暴露在 /openapi/{documentName}.json.
    /// 开发环境暴露全部文档并在 /swagger 提供 UI；
    /// 生产环境仅暴露 ExposeInProduction 的附加文档（主文档需显式配置 ExposeDefaultDocumentInProduction），
    /// 其余文档请求返回 404，且不注册 UI.
    /// </summary>
    /// <param name="app">IApplicationBuilder.</param>
    /// <param name="setupOpenApi">自定义 NSwag 文档中间件配置.</param>
    /// <param name="setupUi">自定义 swagger UI 配置，仅开发环境生效.</param>
    /// <returns>IApplicationBuilder.</returns>
    public static IApplicationBuilder UseOpenScale(this IApplicationBuilder app, Action<OpenApiDocumentMiddlewareSettings>? setupOpenApi = null, Action<SwaggerUiSettings>? setupUi = null)
    {
        var options = app.ApplicationServices.GetRequiredService<IOptions<OpenScaleOptions>>().Value;
        var isDevelopment = app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment();

        // 生产环境拦截未暴露文档的请求，避免内部接口文档泄露
        if (!isDevelopment)
        {
            var exposedDocumentNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (options.ExposeDefaultDocumentInProduction)
            {
                exposedDocumentNames.Add(options.DefaultDocumentName);
            }

            foreach (var document in options.Documents)
            {
                if (document.ExposeInProduction)
                {
                    exposedDocumentNames.Add(document.DocumentName);
                }
            }

            app.Use((context, next) =>
            {
                if (TryGetDocumentName(context.Request.Path, out var documentName) &&
                    !exposedDocumentNames.Contains(documentName))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return Task.CompletedTask;
                }

                return next();
            });
        }

        app.UseOpenApi(c =>
        {
            c.Path = "/openapi/{documentName}.json";
            setupOpenApi?.Invoke(c);

            if (options.IncludeLocalServerAddresses && string.IsNullOrEmpty(options.ServerUrl))
            {
                return;
            }

            // NSwag 返回 HTTP 文档前会用请求地址覆盖生成阶段的 servers。
            var postProcess = c.PostProcess;
            c.PostProcess = (document, request) =>
            {
                var requestServer = document.Servers.FirstOrDefault();
                document.Servers.Clear();
                OpenScaleServiceCollectionExtensions.AddServers(document, request.HttpContext.RequestServices, options);
                if (options.IncludeLocalServerAddresses && requestServer != null &&
                    !document.Servers.Any(s => s.Url == requestServer.Url))
                {
                    document.Servers.Add(requestServer);
                }

                postProcess?.Invoke(document, request);
            };
        });

        if (isDevelopment)
        {
            app.UseSwaggerUi(settings =>
            {
                settings.Path = "/swagger";
                settings.SwaggerRoutes.Add(new SwaggerUiRoute($"/openapi/{options.DefaultDocumentName}.json", options.Title));
                foreach (var document in options.Documents)
                {
                    settings.SwaggerRoutes.Add(new SwaggerUiRoute($"/openapi/{document.DocumentName}.json", document.Title));
                }

                setupUi?.Invoke(settings);
            });
        }

        return app;
    }

    /// <summary>
    /// 解析 /openapi/{documentName}.json 形式的请求路径中的文档名.
    /// </summary>
    /// <param name="path">请求路径.</param>
    /// <param name="documentName">解析出的文档名.</param>
    /// <returns>是否为文档 JSON 请求路径.</returns>
    private static bool TryGetDocumentName(string path, out string documentName)
    {
        documentName = string.Empty;
        const string Prefix = "/openapi/";
        if (path.Length <= Prefix.Length ||
            !path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ||
            !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var name = path[Prefix.Length..^5];
        if (name.Length == 0 || name.Contains('/'))
        {
            return false;
        }

        documentName = name;
        return true;
    }
}
