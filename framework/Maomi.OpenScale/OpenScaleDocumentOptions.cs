// <copyright file="OpenScaleDocumentOptions.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NSwag.Generation.Processors;

namespace Maomi.OpenScale;

/// <summary>
/// 附加文档（机器面）配置：按路由前缀把一部分接口从主文档拆出，单独生成一份自包含文档.
/// </summary>
public class OpenScaleDocumentOptions
{
    /// <summary>
    /// 文档名称，对应 /openapi/{documentName}.json，必须与主文档及其他附加文档不同名.
    /// </summary>
    public string DocumentName { get; set; } = "open";

    /// <summary>
    /// 文档标题.
    /// </summary>
    public string Title { get; set; } = "API";

    /// <summary>
    /// 文档描述.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 文档版本号，为空则使用全局 Version.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    /// 仅包含命中这些路由前缀的接口，前缀按完整路径段匹配.
    /// </summary>
    public List<string> IncludePathPrefixes { get; } = [];

    /// <summary>
    /// 在包含范围内再剔除命中这些路由前缀的接口.
    /// </summary>
    public List<string> ExcludePathPrefixes { get; } = [];

    /// <summary>
    /// 生产环境是否继续暴露本文档，默认 false（仅开发环境暴露）.
    /// </summary>
    public bool ExposeInProduction { get; set; }

    /// <summary>
    /// 本文档专属 operation 处理器.
    /// </summary>
    public List<IOperationProcessor> OperationProcessors { get; } = [];
}
