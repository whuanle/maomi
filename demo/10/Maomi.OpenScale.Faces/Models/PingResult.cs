// <copyright file="PingResult.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.Faces.Models;

/// <summary>
/// 探活结果.
/// </summary>
public class PingResult
{
    /// <summary>
    /// 服务名称.
    /// </summary>
    public string Service { get; set; } = "Maomi.OpenScale.Faces";

    /// <summary>
    /// 服务时间戳.
    /// </summary>
    public long Timestamp { get; set; }
}
