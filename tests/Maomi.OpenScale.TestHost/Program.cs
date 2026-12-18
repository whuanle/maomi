// <copyright file="Program.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Maomi.OpenScale;
using Maomi.OpenScale.TestHost.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddOpenScale(options =>
{
    options.Title = "Test API";
    options.ErrorResponseType = typeof(TestError);

    options.Documents.Add(new OpenScaleDocumentOptions
    {
        DocumentName = "open",
        Title = "Open Face",
        IncludePathPrefixes = { "/api/open" },
        ExposeInProduction = true
    });

    options.Documents.Add(new OpenScaleDocumentOptions
    {
        DocumentName = "inner",
        Title = "Inner Face",
        IncludePathPrefixes = { "/api/inner" }
    });
});

var app = builder.Build();

app.UseOpenScale();
app.MapControllers();

app.Run();

// 供 WebApplicationFactory<Program> 使用的入口标记
public partial class Program
{
}
