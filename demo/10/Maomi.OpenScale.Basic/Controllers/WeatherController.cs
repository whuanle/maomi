// <copyright file="WeatherController.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Mvc;
using Maomi.OpenScale.Basic.Models;

namespace Maomi.OpenScale.Basic.Controllers;

/// <summary>
/// 天气查询接口.
/// </summary>
[ApiController]
[Route("api/weather")]
public class WeatherController : ControllerBase
{
    /// <summary>
    /// 获取天气预报.
    /// </summary>
    /// <param name="days">预报天数.</param>
    /// <returns>天气预报列表.</returns>
    [HttpGet]
    public IEnumerable<WeatherForecast> Get(int days = 3)
    {
        return Enumerable.Range(1, days).Select(index => new WeatherForecast
        {
            Id = Random.Shared.NextInt64(1_000_000_000_000),
            Date = DateTimeOffset.Now.AddDays(index),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = "Sunny",
            TraceId = Guid.NewGuid()
        });
    }
}
