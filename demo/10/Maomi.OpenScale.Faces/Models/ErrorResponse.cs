// <copyright file="ErrorResponse.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.Faces.Models;

/// <summary>
/// 统一错误响应模型.
/// </summary>
public class ErrorResponse
{
    /// <summary>
    /// 请求追踪 ID.
    /// </summary>
    public string? RequestId { get; set; }

    /// <summary>
    /// 错误码.
    /// </summary>
    public int Code { get; set; }

    /// <summary>
    /// 错误信息.
    /// </summary>
    public string? Message { get; set; }
}
