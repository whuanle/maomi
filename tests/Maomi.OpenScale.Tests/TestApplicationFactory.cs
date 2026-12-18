// <copyright file="TestApplicationFactory.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Maomi.OpenScale.Tests;

/// <summary>
/// Maomi.OpenScale.TestHost 内存宿主（默认开发环境）：主文档 v1 + open（生产暴露）+ inner（生产不暴露）两个机器面文档.
/// </summary>
public class TestApplicationFactory : WebApplicationFactory<Program>
{
}

/// <summary>
/// 生产环境内存宿主.
/// </summary>
public class ProductionApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// 配置宿主环境为生产环境.
    /// </summary>
    /// <param name="builder">IWebHostBuilder.</param>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
    }
}
