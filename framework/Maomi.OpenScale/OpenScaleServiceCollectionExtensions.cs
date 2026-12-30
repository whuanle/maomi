// <copyright file="OpenScaleServiceCollectionExtensions.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NJsonSchema.Generation;
using NSwag;
using NSwag.Generation.AspNetCore;
using Maomi.OpenScale.Processors;
using Maomi.OpenScale.Schema;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Maomi.OpenScale;

/// <summary>
/// Maomi.OpenScale 服务注册扩展.
/// </summary>
public static class OpenScaleServiceCollectionExtensions
{
    /// <summary>
    /// 注册 Maomi.OpenScale：生成一份主文档（内部接口），并为 <see cref="OpenScaleOptions.Documents"/> 中的每个附加文档（机器面）单独注册一份文档.
    /// 主文档自动排除所有附加文档的包含前缀，各附加文档仅包含命中自身前缀的接口，且经 schema 裁剪后自包含.
    /// </summary>
    /// <param name="services">IServiceCollection.</param>
    /// <param name="configure">Maomi.OpenScale 配置，注册期立即执行.</param>
    /// <returns>IServiceCollection.</returns>
    public static IServiceCollection AddOpenScale(this IServiceCollection services, Action<OpenScaleOptions>? configure = null)
    {
        var options = new OpenScaleOptions();
        configure?.Invoke(options);
        Validate(options);

        // 文档列表在注册期确定，以单例注入，供文档生成期与中间件读取
        services.AddSingleton(Options.Create(options));

        // 主文档：内部接口（DocumentName 在 ConfigureDocument 中设置）
        services.AddOpenApiDocument((settings, serviceProvider) =>
        {
            ConfigureDocument(settings, serviceProvider, options, null);
        });

        foreach (var document in options.Documents)
        {
            services.AddOpenApiDocument((settings, serviceProvider) =>
            {
                ConfigureDocument(settings, serviceProvider, options, document);
            });
        }

        return services;
    }

    /// <summary>
    /// 把外部服务地址与本机监听地址写入文档 servers.
    /// </summary>
    /// <param name="document">OpenAPI 文档.</param>
    /// <param name="serviceProvider">服务提供者.</param>
    /// <param name="options">Maomi.OpenScale 配置.</param>
    internal static void AddServers(OpenApiDocument document, IServiceProvider serviceProvider, OpenScaleOptions options)
    {
        if (!string.IsNullOrEmpty(options.ServerUrl))
        {
            document.Servers.Add(new OpenApiServer
            {
                Url = options.ServerUrl,
                Description = "User-defined service address"
            });
        }

        if (!options.IncludeLocalServerAddresses)
        {
            return;
        }

        var server = serviceProvider.GetService<IServer>();
        var serverAddressesFeature = server?.Features.Get<IServerAddressesFeature>();
        if (serverAddressesFeature != null)
        {
            foreach (var address in serverAddressesFeature.Addresses)
            {
                if (document.Servers.Any(s => s.Url == address))
                {
                    continue;
                }

                document.Servers.Add(new OpenApiServer
                {
                    Url = address,
                    Description = "Local service address"
                });
            }
        }
    }

    /// <summary>
    /// 校验文档配置的合法性.
    /// </summary>
    /// <param name="options">Maomi.OpenScale 配置.</param>
    private static void Validate(OpenScaleOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.DefaultDocumentName))
        {
            throw new InvalidOperationException("Maomi.OpenScale 主文档名称不能为空。");
        }

        if (options.ErrorResponseType != null && options.ErrorResponseType.IsValueType)
        {
            throw new InvalidOperationException("Maomi.OpenScale 统一错误响应类型必须是引用类型（模型类）。");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var document in options.Documents)
        {
            if (string.IsNullOrWhiteSpace(document.DocumentName))
            {
                throw new InvalidOperationException("Maomi.OpenScale 附加文档名称不能为空。");
            }

            if (!names.Add(document.DocumentName))
            {
                throw new InvalidOperationException($"Maomi.OpenScale 附加文档名称重复：{document.DocumentName}。");
            }

            if (document.DocumentName.Equals(options.DefaultDocumentName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Maomi.OpenScale 附加文档不能与主文档同名：{document.DocumentName}。");
            }

            if (document.IncludePathPrefixes.Count == 0)
            {
                throw new InvalidOperationException($"Maomi.OpenScale 附加文档 {document.DocumentName} 未声明 IncludePathPrefixes，无法与主文档区分接口范围。");
            }
        }
    }

    /// <summary>
    /// 配置单份文档的 NSwag 生成设置.
    /// </summary>
    /// <param name="settings">NSwag 文档生成设置.</param>
    /// <param name="serviceProvider">服务提供者，供 PostProcess 读取运行时信息.</param>
    /// <param name="options">Maomi.OpenScale 配置.</param>
    /// <param name="document">附加文档配置；为空表示主文档.</param>
    private static void ConfigureDocument(AspNetCoreOpenApiDocumentGeneratorSettings settings, IServiceProvider serviceProvider, OpenScaleOptions options, OpenScaleDocumentOptions? document)
    {
        var isDefaultDocument = document == null;
        settings.DocumentName = isDefaultDocument ? options.DefaultDocumentName : document!.DocumentName;
        settings.Title = isDefaultDocument ? options.Title : document!.Title;
        settings.Version = isDefaultDocument ? options.Version : (document!.Version ?? options.Version);
        settings.Description = isDefaultDocument ? options.Description : document!.Description;

        // schema 生成与接口实际序列化保持一致的 System.Text.Json 配置
        var serializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };
        serializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.ConfigureSerializerOptions?.Invoke(serializerOptions);

        if (settings.SchemaSettings is SystemTextJsonSchemaGeneratorSettings stjSettings)
        {
            stjSettings.SerializerOptions = serializerOptions;
        }

        foreach (var typeMapper in options.TypeMappers)
        {
            settings.SchemaSettings.TypeMappers.Add(typeMapper);
        }

        // 路径过滤最先执行，被剔除的接口不再走后续处理器
        if (isDefaultDocument)
        {
            // 主文档排除所有附加文档的包含前缀
            var facePrefixes = options.Documents
                .SelectMany(d => d.IncludePathPrefixes)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (facePrefixes.Count > 0)
            {
                settings.OperationProcessors.Add(PathPrefixOperationProcessor.CreateExclude(facePrefixes));
            }
        }
        else
        {
            settings.OperationProcessors.Add(new PathPrefixOperationProcessor(document!.IncludePathPrefixes, document.ExcludePathPrefixes));
        }

        settings.OperationProcessors.Add(new EndpointGroupTagOperationProcessor());

        if (options.ErrorResponseType != null)
        {
            settings.OperationProcessors.Add(new ErrorResponseOperationProcessor(options.ErrorResponseType, options.ErrorResponseStatusCodes));
        }

        foreach (var processor in options.OperationProcessors)
        {
            settings.OperationProcessors.Add(processor);
        }

        if (!isDefaultDocument)
        {
            foreach (var processor in document!.OperationProcessors)
            {
                settings.OperationProcessors.Add(processor);
            }
        }

        options.ConfigureDocument?.Invoke(settings, serviceProvider);

        settings.PostProcess = generated =>
        {
            AddServers(generated, serviceProvider, options);

            // 路径过滤只管 operations，components.schemas 仍是全库注册表；按本文档可达性裁剪使其自包含
            if (options.PruneUnreferencedSchemas)
            {
                OpenApiSchemaPruner.Prune(generated);
            }
        };
    }
}
