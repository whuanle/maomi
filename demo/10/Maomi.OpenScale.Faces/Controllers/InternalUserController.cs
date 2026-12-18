// <copyright file="InternalUserController.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Mvc;
using Maomi.OpenScale.Faces.Models;

namespace Maomi.OpenScale.Faces.Controllers;

/// <summary>
/// 内部用户接口（仅出现在主文档 v1）.
/// </summary>
[ApiController]
[Route("api/internal/user")]
public class InternalUserController : ControllerBase
{
    /// <summary>
    /// 获取当前用户.
    /// </summary>
    /// <returns>用户信息.</returns>
    [HttpGet]
    public UserInfo Get()
    {
        return new UserInfo { Id = 9527_0000_0000L, Name = "内部用户" };
    }
}
