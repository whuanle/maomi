// <copyright file="OpenScaleOptions.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NJsonSchema.Generation.TypeMappers;
using NSwag.Generation.AspNetCore;
using NSwag.Generation.Processors;
using Maomi.OpenScale.TypeMappers;
using System.Text.Json;

namespace Maomi.OpenScale;

/// <summary>
/// Maomi.OpenScale 全局配置.
/// </summary>
public class OpenScaleOptions
{
    /// <summary>
    /// 主文档（内部接口文档）名称，对应 /openapi/{documentName}.json.
    /// </summary>
    public string DefaultDocumentName { get; set; } = "v1";

    /// <summary>
    /// 主文档标题.
    /// </summary>
    public string Title { get; set; } = "API";

    /// <summary>
    /// 主文档描述.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 文档版本号，附加文档未单独配置版本号时也使用该值.
    /// </summary>
    public string Version { get; set; } = "v1";

    /// <summary>
    /// 附加文档（机器面）列表，每份文档按路由前缀从接口中拆分出来.
    /// </summary>
    public List<OpenScaleDocumentOptions> Documents { get; } = [];

    /// <summary>
    /// 统一错误响应模型类型，设置后每个接口都会补上错误响应定义；为空则不注入.
    /// </summary>
    public Type? ErrorResponseType { get; set; }

    /// <summary>
    /// 统一错误响应注入的状态码.
    /// </summary>
    public string[] ErrorResponseStatusCodes { get; set; } = ["400", "401", "403", "409", "500"];

    /// <summary>
    /// 是否按可达性裁剪各文档的 components.schemas，使每份文档自包含，默认开启.
    /// </summary>
    public bool PruneUnreferencedSchemas { get; set; } = true;

    /// <summary>
    /// 写入各文档 servers 的外部服务地址，为空则不写入.
    /// </summary>
    public string? ServerUrl { get; set; }

    /// <summary>
    /// 是否将本机监听地址（IServerAddressesFeature）追加到各文档 servers，默认开启.
    /// </summary>
    public bool IncludeLocalServerAddresses { get; set; } = true;

    /// <summary>
    /// 生产环境是否继续暴露主文档，默认 false（主文档视为内部接口文档，仅开发环境暴露）.
    /// </summary>
    public bool ExposeDefaultDocumentInProduction { get; set; }

    /// <summary>
    /// 自定义 schema 生成的 System.Text.Json 序列化选项，使其与接口实际序列化行为一致；为空使用 Maomi.OpenScale 默认配置.
    /// </summary>
    public Action<JsonSerializerOptions>? ConfigureSerializerOptions { get; set; }

    /// <summary>
    /// schema 类型映射器，默认已注册 long、DateTimeOffset、Guid 三个映射.
    /// </summary>
    public List<ITypeMapper> TypeMappers { get; } = [new LongTypeMapper(), new DateTimeOffsetTypeMapper(), new GuidTypeMapper()];

    /// <summary>
    /// 作用于所有文档的全局 operation 处理器.
    /// </summary>
    public List<IOperationProcessor> OperationProcessors { get; } = [];

    /// <summary>
    /// 每份文档生成设置的最后自定义入口（NSwag 层面），在 Maomi.OpenScale 内置配置之后执行.
    /// </summary>
    public Action<AspNetCoreOpenApiDocumentGeneratorSettings, IServiceProvider>? ConfigureDocument { get; set; }
}
