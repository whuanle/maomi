// <copyright file="OpenScaleDocumentTests.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using System.Text.Json;
using Maomi.OpenScale.Schema;
using NJsonSchema;
using NSwag;
using Xunit;

namespace Maomi.OpenScale.Tests;

public class OpenScaleDocumentTests : IClassFixture<TestApplicationFactory>
{
    private readonly TestApplicationFactory _factory;

    public OpenScaleDocumentTests(TestApplicationFactory factory)
    {
        _factory = factory;
    }

    /// <summary>并发裁剪不同文档时保留可达的环形引用，删除不可达环，重复裁剪结果不变。</summary>
    [Fact]
    public async Task ConcurrentPruningKeepsOnlyReachableCycles()
    {
        await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() =>
        {
            var document = new OpenApiDocument { SchemaType = SchemaType.OpenApi3 };
            var nodes = Enumerable.Range(0, 4).Select(_ => new JsonSchema { Type = JsonObjectType.Object }).ToArray();
            for (int j = 0; j < nodes.Length; j++)
            {
                nodes[j].Properties["next"] = new JsonSchemaProperty { Reference = nodes[j ^ 1] };
                document.Components.Schemas[$"Node{j}"] = nodes[j];
            }

            int first = i % 2 == 0 ? 0 : 2;
            var schema = new JsonSchema { Reference = nodes[first] };
            var response = new OpenApiResponse { Content = { ["application/json"] = new OpenApiMediaType { Schema = schema } } };
            var operation = new OpenApiOperation { Responses = { ["200"] = response } };
            document.Paths["/nodes"] = new OpenApiPathItem { ["get"] = operation };

            OpenApiSchemaPruner.Prune(document);
            OpenApiSchemaPruner.Prune(document);
            Assert.Equal(2, document.Components.Schemas.Count);
            Assert.Same(nodes[first], document.Components.Schemas[$"Node{first}"]);
            Assert.Same(nodes[first + 1], document.Components.Schemas[$"Node{first + 1}"]);
            using var json = JsonDocument.Parse(document.ToJson());
            Assert.Equal(2, json.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject().Count());
        })));
    }

    /// <summary>裁剪保留嵌套引用，后续调用应读取当前文档中的引用.</summary>
    [Fact]
    public void PruningReadsCurrentReferencesAndKeepsNestedSchemas()
    {
        var document = new OpenApiDocument();
        var parent = new JsonSchema();
        var child = new JsonSchema();
        parent.Properties["items"] = new JsonSchemaProperty
        {
            Type = JsonObjectType.Array,
            Item = new JsonSchema { Reference = child }
        };
        document.Components.Schemas["Parent"] = parent;
        document.Components.Schemas["Child"] = child;
        document.Components.Schemas["Unused"] = new JsonSchema();
        var media = new OpenApiMediaType { Schema = new JsonSchema { OneOf = { new JsonSchema { Reference = parent } } } };
        var operation = new OpenApiOperation();
        operation.Responses["200"] = new OpenApiResponse { Content = { ["application/json"] = media } };
        document.Paths["/items"] = new OpenApiPathItem { ["get"] = operation };

        OpenApiSchemaPruner.Prune(document);
        Assert.Same(parent, document.Components.Schemas["Parent"]);
        Assert.Same(child, document.Components.Schemas["Child"]);
        Assert.False(document.Components.Schemas.ContainsKey("Unused"));

        media.Schema = new JsonSchema { Reference = child };
        OpenApiSchemaPruner.Prune(document);
        Assert.Same(child, Assert.Single(document.Components.Schemas).Value);
    }

    [Fact]
    public async Task Default_document_excludes_face_paths()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.True(response.IsSuccessStatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = json.RootElement.GetProperty("paths");

        Assert.True(paths.TryGetProperty("/api/weather", out _));
        // /api/openx 不命中 /api/open 前缀（按路径段匹配），保留在主文档
        Assert.True(paths.TryGetProperty("/api/openx", out _));
        Assert.False(paths.TryGetProperty("/api/open/ping", out _));
        Assert.False(paths.TryGetProperty("/api/inner/secret", out _));
    }

    [Fact]
    public async Task Face_document_contains_only_face_paths()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/open.json");
        Assert.True(response.IsSuccessStatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = json.RootElement.GetProperty("paths");

        Assert.True(paths.TryGetProperty("/api/open/ping", out _));
        Assert.False(paths.TryGetProperty("/api/weather", out _));
        Assert.False(paths.TryGetProperty("/api/openx", out _));
        Assert.False(paths.TryGetProperty("/api/inner/secret", out _));
    }

    [Fact]
    public async Task Face_document_is_self_contained()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/open.json");
        Assert.True(response.IsSuccessStatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var schemas = json.RootElement.GetProperty("components").GetProperty("schemas");

        // open 机器面可达的 schema：PingResult + 统一错误 TestError
        Assert.True(schemas.TryGetProperty("PingResult", out _));
        Assert.True(schemas.TryGetProperty("TestError", out _));

        // 主文档接口的 WeatherForecast 不可达，应被裁剪
        Assert.False(schemas.TryGetProperty("WeatherForecast", out _));
    }

    [Fact]
    public async Task Type_mappers_map_types_to_string()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.True(response.IsSuccessStatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var forecast = json.RootElement
            .GetProperty("components")
            .GetProperty("schemas")
            .GetProperty("WeatherForecast")
            .GetProperty("properties");

        // long / DateTimeOffset / Guid 均映射为字符串
        Assert.Equal("string", forecast.GetProperty("id").GetProperty("type").GetString());
        Assert.Equal("string", forecast.GetProperty("date").GetProperty("type").GetString());
        Assert.Equal("string", forecast.GetProperty("traceId").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Error_responses_added_to_operations()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.True(response.IsSuccessStatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var operation = json.RootElement
            .GetProperty("paths")
            .GetProperty("/api/weather")
            .GetProperty("get");
        var responses = operation.GetProperty("responses");

        foreach (var statusCode in new[] { "400", "401", "403", "409", "500" })
        {
            Assert.True(responses.TryGetProperty(statusCode, out var errorResponse), $"缺少 {statusCode} 错误响应");
            var content = errorResponse.GetProperty("content");
            var refValue = content.GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
            Assert.Contains("TestError", refValue, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Production_exposes_only_configured_faces()
    {
        using var factory = new ProductionApplicationFactory();
        var client = factory.CreateClient();

        // 主文档与未暴露的机器面返回 404
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("/openapi/inner.json")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("/swagger")).StatusCode);

        // 配置了 ExposeInProduction 的机器面仍可用
        var response = await client.GetAsync("/openapi/open.json");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Development_exposes_all_documents_and_ui()
    {
        var client = _factory.CreateClient();

        Assert.True((await client.GetAsync("/openapi/v1.json")).IsSuccessStatusCode);
        Assert.True((await client.GetAsync("/openapi/open.json")).IsSuccessStatusCode);
        Assert.True((await client.GetAsync("/openapi/inner.json")).IsSuccessStatusCode);
        Assert.True((await client.GetAsync("/swagger")).IsSuccessStatusCode);
    }
}
