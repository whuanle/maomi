// <copyright file="EndpointGroupTagOperationProcessor.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NSwag.Generation.AspNetCore;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;

namespace Maomi.OpenScale.Processors;

/// <summary>
/// 优先使用接口的分组名（[EndpointGroupName] 或 ApiExplorerSettings 分组）作为文档 Tag，无分组时保留默认 Tag（通常为 Controller 名称）.
/// </summary>
public class EndpointGroupTagOperationProcessor : IOperationProcessor
{
    /// <inheritdoc/>
    public bool Process(OperationProcessorContext context)
    {
        if (context is AspNetCoreOperationProcessorContext aspNetContext &&
            !string.IsNullOrEmpty(aspNetContext.ApiDescription.GroupName))
        {
            context.OperationDescription.Operation.Tags.Clear();
            context.OperationDescription.Operation.Tags.Add(aspNetContext.ApiDescription.GroupName);
        }

        return true;
    }
}
