// <copyright file="TestModels.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.TestHost.Models;

/// <summary>
/// 测试用天气预报模型.
/// </summary>
public class WeatherForecast
{
    /// <summary>
    /// long ID.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 时间.
    /// </summary>
    public DateTimeOffset Date { get; set; }

    /// <summary>
    /// 概要.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Guid.
    /// </summary>
    public Guid TraceId { get; set; }
}

/// <summary>
/// 测试用探活结果.
/// </summary>
public class PingResult
{
    /// <summary>
    /// 服务名.
    /// </summary>
    public string Service { get; set; } = "test";
}

/// <summary>
/// 测试用统一错误响应模型.
/// </summary>
public class TestError
{
    /// <summary>
    /// 追踪 ID.
    /// </summary>
    public string? RequestId { get; set; }

    /// <summary>
    /// 错误码.
    /// </summary>
    public int Code { get; set; }
}
