// <copyright file="LongTypeMapper.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NJsonSchema;
using NJsonSchema.Generation.TypeMappers;

namespace Maomi.OpenScale.TypeMappers;

/// <summary>
/// long 映射为字符串类型，避免前端 JavaScript 精度丢失.
/// </summary>
public class LongTypeMapper : ITypeMapper
{
    /// <inheritdoc/>
    Type ITypeMapper.MappedType => typeof(long);

    /// <inheritdoc/>
    bool ITypeMapper.UseReference => false;

    /// <inheritdoc/>
    void ITypeMapper.GenerateSchema(JsonSchema schema, TypeMapperContext context)
    {
        schema.Type = JsonObjectType.String;
        schema.Format = JsonFormatStrings.Long;
        schema.Example = "1415926535897934852";
        schema.Minimum = 0;
    }
}
