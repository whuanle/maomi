// <copyright file="TestControllers.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Mvc;
using Maomi.OpenScale.TestHost.Models;

namespace Maomi.OpenScale.TestHost.Controllers;

/// <summary>
/// 内部接口（主文档）.
/// </summary>
[ApiController]
[Route("api/weather")]
public class WeatherController : ControllerBase
{
    /// <summary>
    /// 获取天气.
    /// </summary>
    /// <returns>天气预报.</returns>
    [HttpGet]
    public WeatherForecast Get()
    {
        return new WeatherForecast { Id = long.MaxValue - 1, Date = DateTimeOffset.Now, TraceId = Guid.NewGuid() };
    }
}

/// <summary>
/// 能力开放机器面接口（open 文档）.
/// </summary>
[ApiController]
[Route("api/open/ping")]
public class PingController : ControllerBase
{
    /// <summary>
    /// 探活.
    /// </summary>
    /// <returns>探活结果.</returns>
    [HttpGet]
    public PingResult Get()
    {
        return new PingResult();
    }
}

/// <summary>
/// 内部机器面接口（inner 文档）.
/// </summary>
[ApiController]
[Route("api/inner/secret")]
public class SecretController : ControllerBase
{
    /// <summary>
    /// 密钥.
    /// </summary>
    /// <returns>密钥字符串.</returns>
    [HttpGet]
    public string Get()
    {
        return "secret";
    }
}

/// <summary>
/// 前缀近似接口：/api/openx 不应命中 /api/open 前缀（open 文档）.
/// </summary>
[ApiController]
[Route("api/openx")]
public class OpenLikeController : ControllerBase
{
    /// <summary>
    /// 近似路径.
    /// </summary>
    /// <returns>字符串.</returns>
    [HttpGet]
    public string Get()
    {
        return "openx";
    }
}
