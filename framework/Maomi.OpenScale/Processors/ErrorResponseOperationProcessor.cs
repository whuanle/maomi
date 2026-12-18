// <copyright file="ErrorResponseOperationProcessor.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NSwag;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;

namespace Maomi.OpenScale.Processors;

/// <summary>
/// 为每个接口注入统一错误响应定义，错误模型类型可配置.
/// </summary>
public class ErrorResponseOperationProcessor : IOperationProcessor
{
    private readonly Type _errorResponseType;
    private readonly IReadOnlyList<string> _statusCodes;
    private readonly string _description;

    /// <summary>
    /// Initializes a new instance of the <see cref="ErrorResponseOperationProcessor"/> class.
    /// </summary>
    /// <param name="errorResponseType">统一错误响应模型类型.</param>
    /// <param name="statusCodes">注入错误响应的状态码，为空默认 400/401/403/409/500.</param>
    /// <param name="description">响应描述.</param>
    public ErrorResponseOperationProcessor(Type errorResponseType, IEnumerable<string>? statusCodes = null, string description = "An error occurred in the request.")
    {
        _errorResponseType = errorResponseType ?? throw new ArgumentNullException(nameof(errorResponseType));
        _statusCodes = statusCodes?.ToList() ?? ["400", "401", "403", "409", "500"];
        _description = description;
    }

    /// <inheritdoc/>
    public bool Process(OperationProcessorContext context)
    {
        // 生成（或复用）错误模型定义，注册进 components.schemas
        var schema = context.SchemaResolver.HasSchema(_errorResponseType, false)
            ? context.SchemaResolver.GetSchema(_errorResponseType, false)
            : context.SchemaGenerator.Generate(_errorResponseType, context.SchemaResolver);

        // 包一层 $ref 引用，错误模型只出现在 components.schemas 一份，而不是每个接口内联
        var reference = new NJsonSchema.JsonSchema
        {
            Reference = schema
        };

        foreach (var statusCode in _statusCodes)
        {
            context.OperationDescription.Operation.Responses[statusCode] = new OpenApiResponse
            {
                Description = _description,
                Content =
                {
                    ["application/json"] = new OpenApiMediaType { Schema = reference }
                }
            };
        }

        return true;
    }
}
