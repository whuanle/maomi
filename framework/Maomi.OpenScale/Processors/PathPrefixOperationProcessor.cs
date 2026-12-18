// <copyright file="PathPrefixOperationProcessor.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;

namespace Maomi.OpenScale.Processors;

/// <summary>
/// 按路由前缀包含/剔除接口的 operation 处理器：返回 false 的接口不写入当前文档.
/// </summary>
public class PathPrefixOperationProcessor : IOperationProcessor
{
    private readonly IReadOnlyList<string> _includePathPrefixes;
    private readonly IReadOnlyList<string> _excludePathPrefixes;

    /// <summary>
    /// Initializes a new instance of the <see cref="PathPrefixOperationProcessor"/> class.
    /// </summary>
    /// <param name="includePathPrefixes">仅保留命中前缀的接口，空列表表示不限制.</param>
    /// <param name="excludePathPrefixes">命中前缀的接口直接剔除.</param>
    public PathPrefixOperationProcessor(IReadOnlyList<string>? includePathPrefixes = null, IReadOnlyList<string>? excludePathPrefixes = null)
    {
        _includePathPrefixes = includePathPrefixes ?? [];
        _excludePathPrefixes = excludePathPrefixes ?? [];
    }

    /// <summary>
    /// 创建仅剔除命中前缀接口的处理器.
    /// </summary>
    /// <param name="pathPrefixes">要剔除的路由前缀.</param>
    /// <returns><see cref="PathPrefixOperationProcessor"/>.</returns>
    public static PathPrefixOperationProcessor CreateExclude(IReadOnlyList<string> pathPrefixes)
    {
        return new PathPrefixOperationProcessor(null, pathPrefixes);
    }

    /// <inheritdoc/>
    public bool Process(OperationProcessorContext context)
    {
        var path = context.OperationDescription.Path;

        // 命中排除前缀，直接剔除
        for (var i = 0; i < _excludePathPrefixes.Count; i++)
        {
            if (HasPathPrefix(path, _excludePathPrefixes[i]))
            {
                return false;
            }
        }

        // 限制了包含前缀时，未命中任何前缀的接口剔除
        if (_includePathPrefixes.Count > 0)
        {
            for (var i = 0; i < _includePathPrefixes.Count; i++)
            {
                if (HasPathPrefix(path, _includePathPrefixes[i]))
                {
                    return true;
                }
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// 按完整路径段判断前缀命中：相等或以 prefix + "/" 开头，避免 /api/open 误命中 /api/openxxx.
    /// </summary>
    /// <param name="path">接口完整路径.</param>
    /// <param name="prefix">路由前缀.</param>
    /// <returns>是否命中.</returns>
    private static bool HasPathPrefix(string? path, string prefix)
    {
        return !string.IsNullOrEmpty(path)
            && (path.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase));
    }
}
