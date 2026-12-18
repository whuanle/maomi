// <copyright file="OpenFaceController.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Mvc;
using Maomi.OpenScale.Faces.Models;

namespace Maomi.OpenScale.Faces.Controllers;

/// <summary>
/// 能力开放接口（出现在 open 机器面文档）.
/// </summary>
[ApiController]
[Route("api/open")]
public class OpenFaceController : ControllerBase
{
    /// <summary>
    /// 探活.
    /// </summary>
    /// <returns>探活结果.</returns>
    [HttpGet("ping")]
    public PingResult Ping()
    {
        return new PingResult { Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds() };
    }

    /// <summary>
    /// 查询服务信息.
    /// </summary>
    /// <param name="verbose">是否返回详细信息.</param>
    /// <returns>探活结果.</returns>
    [HttpGet("info")]
    public PingResult Info(bool verbose = false)
    {
        return new PingResult { Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds() };
    }
}
