// <copyright file="WeatherForecast.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.Basic.Models;

/// <summary>
/// 天气预报.
/// </summary>
public class WeatherForecast
{
    /// <summary>
    /// 记录 ID（long，文档中映射为字符串避免前端精度丢失）.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 日期（DateTimeOffset，文档中映射为毫秒时间戳字符串）.
    /// </summary>
    public DateTimeOffset Date { get; set; }

    /// <summary>
    /// 温度（摄氏度）.
    /// </summary>
    public int TemperatureC { get; set; }

    /// <summary>
    /// 概要.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// 追踪 ID（Guid，文档中映射为 uuid 字符串）.
    /// </summary>
    public Guid TraceId { get; set; }
}
