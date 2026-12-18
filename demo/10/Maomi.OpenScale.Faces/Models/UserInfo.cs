// <copyright file="UserInfo.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.OpenScale.Faces.Models;

/// <summary>
/// 内部用户信息.
/// </summary>
public class UserInfo
{
    /// <summary>
    /// 用户 ID（long）.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 用户名.
    /// </summary>
    public string Name { get; set; } = string.Empty;
}
