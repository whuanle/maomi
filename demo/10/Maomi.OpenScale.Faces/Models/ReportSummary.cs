// <copyright file="ReportSummary.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.Faces.Models;

/// <summary>
/// 报表摘要.
/// </summary>
public class ReportSummary
{
    /// <summary>
    /// 报表 ID（long）.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 报表名称.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 生成时间.
    /// </summary>
    public DateTimeOffset GeneratedAt { get; set; }
}
