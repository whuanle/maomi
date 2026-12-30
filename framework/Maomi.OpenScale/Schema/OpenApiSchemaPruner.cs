// <copyright file="OpenApiSchemaPruner.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using NJsonSchema;
using NSwag;

namespace Maomi.OpenScale.Schema;

/// <summary>
/// OpenAPI 文档 schema 裁剪器：按可达性裁剪 components.schemas，使每份文档自包含.
/// </summary>
public static class OpenApiSchemaPruner
{
    private static readonly ConditionalWeakTable<Type, PropertyInfo[]> ChildProperties = new();

    /// <summary>
    /// 裁剪文档 components.schemas 至仅保留本文档操作可达的定义.
    /// NSwag 按全部控制器生成 schema 注册表，路径级处理器（Include/Exclude 前缀过滤）不会回收被剔除操作引用的定义，
    /// 导致每份文档都携带全库 schema，机器面文档不自包含、接入方据此生成客户端时混入无关模型与告警.
    /// </summary>
    /// <param name="document">待裁剪的 OpenAPI 文档.</param>
    public static void Prune(OpenApiDocument document)
    {
        var components = document.Components?.Schemas;
        if (components == null || components.Count == 0)
        {
            return;
        }

        // 定义实例（含 components 包装实例）→ 逻辑名，用于把 $ref 解析回 components 键
        var nameByDefinition = new Dictionary<JsonSchema, string>(components.Count, ReferenceEqualityComparer.Instance);
        foreach (var pair in components)
        {
            nameByDefinition.TryAdd(pair.Value, pair.Key);
            if (pair.Value.Reference != null)
            {
                nameByDefinition.TryAdd(pair.Value.Reference, pair.Key);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<JsonSchema>();

        // 种子 = 组件定义树之外的全部 schema 引用（operations 请求/响应/头/参数、path 级参数、ExpectedSchemas、回调等）。
        // NSwag 序列化时会遍历整张文档对象图并解析每个 $ref，任何位置漏收集都会留下悬空引用导致 ToJson 失败，
        // 因此这里按 NSwag 对象模型做反射遍历，而不是只枚举 operations。
        CollectExternalSchemaReferences(document, pending, new HashSet<object>(ReferenceEqualityComparer.Instance));

        while (pending.Count > 0)
        {
            var node = pending.Dequeue();
            if (node == null)
            {
                continue;
            }

            var target = node.Reference ?? node;
            if (nameByDefinition.TryGetValue(target, out var name) && visited.Add(name))
            {
                EnqueueSchemaChildren(target, pending);
                if (target.Reference != null)
                {
                    // components 里存的也可能是包装实例，真实定义体在 Reference 上
                    EnqueueSchemaChildren(target.Reference, pending);
                }
            }

            if (node != target)
            {
                // 包装实例自身可能还带组合子引用（如 nullable oneOf 包 $ref）
                EnqueueSchemaChildren(node, pending);
            }
        }

        foreach (var key in components.Keys.Where(key => !visited.Contains(key)).ToList())
        {
            components.Remove(key);
        }
    }

    /// <summary>
    /// 反射遍历文档对象图，收集组件定义树之外出现的全部 schema 引用目标（$ref 解析后的定义实例）.
    /// 只下钻 NSwag/NJsonSchema 命名空间的属性图与容器值，ExtensionData（原始 JSON）跳过.
    /// </summary>
    /// <param name="node">当前遍历节点.</param>
    /// <param name="pending">待访问的 schema 引用队列.</param>
    /// <param name="graphSeen">已访问对象集合，防止环.</param>
    private static void CollectExternalSchemaReferences(object? node, Queue<JsonSchema> pending, HashSet<object> graphSeen)
    {
        if (node == null || node is string || node is ValueType || !graphSeen.Add(node))
        {
            return;
        }

        if (node is JsonSchema schema)
        {
            if (schema.Reference != null)
            {
                pending.Enqueue(schema.Reference);
            }

            // 无引用的内联 schema 还可能嵌套组合子引用（如 nullable oneOf 包 $ref），继续下钻
            EnqueueChildNodes(schema, pending, graphSeen);
            return;
        }

        // 容器（字典/序列）下钻其值；OpenApiPathItem/OpenApiHeaders 等「既是字典又是 POCO」的类型还需继续走属性（如 path 级 Parameters）
        if (node is IDictionary dictionary)
        {
            foreach (var value in dictionary.Values)
            {
                CollectExternalSchemaReferences(value, pending, graphSeen);
            }
        }
        else if (node is IEnumerable sequence)
        {
            foreach (var element in sequence)
            {
                CollectExternalSchemaReferences(element, pending, graphSeen);
            }
        }

        // components 整体跳过：定义树内部的引用由 BFS 的 EnqueueSchemaChildren 按可达性传递，避免「被裁剪定义的内部引用」反向保活其它定义
        if (node is OpenApiDocument document)
        {
            CollectExternalSchemaReferences(document.Paths, pending, graphSeen);
            CollectExternalSchemaReferences(document.SecurityDefinitions, pending, graphSeen);
            return;
        }

        var type = node.GetType();
        if (type.Namespace == null || (!type.Namespace.StartsWith("NSwag", StringComparison.Ordinal) && !type.Namespace.StartsWith("NJsonSchema", StringComparison.Ordinal)))
        {
            return;
        }

        EnqueueChildNodes(node, pending, graphSeen);
    }

    /// <summary>
    /// 反射枚举对象的公共可读属性并逐个下钻（跳过索引器与 ExtensionData 原始扩展数据）.
    /// </summary>
    /// <param name="node">当前对象.</param>
    /// <param name="pending">待访问的 schema 引用队列.</param>
    /// <param name="graphSeen">已访问对象集合，防止环.</param>
    private static void EnqueueChildNodes(object node, Queue<JsonSchema> pending, HashSet<object> graphSeen)
    {
        // 只缓存属性元数据。字符串和值类型在遍历入口就会被排除，无需反射取值或装箱。
        var properties = ChildProperties.GetValue(node.GetType(), static type =>
            type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.CanRead && property.Name != "ExtensionData" && property.Name != "Parent"
                    && property.PropertyType != typeof(string) && !property.PropertyType.IsValueType
                    && property.GetIndexParameters().Length == 0)
                .ToArray());
        foreach (var property in properties)
        {
            object? value;
            try
            {
                value = property.GetValue(node);
            }
            catch (Exception)
            {
                // 个别派生属性可能抛错，跳过即可
                continue;
            }

            CollectExternalSchemaReferences(value, pending, graphSeen);
        }
    }

    /// <summary>
    /// 把 schema 的子引用（属性/数组项/附加属性/取反/allOf·anyOf·oneOf）加入待访问队列.
    /// </summary>
    /// <param name="schema">当前 schema.</param>
    /// <param name="pending">待访问的 schema 引用队列.</param>
    private static void EnqueueSchemaChildren(JsonSchema schema, Queue<JsonSchema> pending)
    {
        foreach (var property in schema.Properties.Values)
        {
            pending.Enqueue(property);
        }

        if (schema.Item is { } item)
        {
            pending.Enqueue(item);
        }

        if (schema.AdditionalPropertiesSchema is { } additionalProperties)
        {
            pending.Enqueue(additionalProperties);
        }

        if (schema.Not is { } notSchema)
        {
            pending.Enqueue(notSchema);
        }

        foreach (var child in schema.AllOf)
        {
            pending.Enqueue(child);
        }

        foreach (var child in schema.AnyOf)
        {
            pending.Enqueue(child);
        }

        foreach (var child in schema.OneOf)
        {
            pending.Enqueue(child);
        }
    }
}
