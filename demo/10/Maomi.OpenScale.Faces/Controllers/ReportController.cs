// <copyright file="ReportController.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Mvc;
using Maomi.OpenScale.Faces.Models;

namespace Maomi.OpenScale.Faces.Controllers;

/// <summary>
/// 报表接口（出现在 report 机器面文档）.
/// </summary>
[ApiController]
[Route("api/report")]
public class ReportController : ControllerBase
{
    /// <summary>
    /// 获取报表摘要.
    /// </summary>
    /// <returns>报表摘要.</returns>
    [HttpGet]
    public ReportSummary Get()
    {
        return new ReportSummary
        {
            Id = 88_0000_0000L,
            Name = "日报表",
            GeneratedAt = DateTimeOffset.Now
        };
    }
}
