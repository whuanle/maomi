// <copyright file="DateTimeOffsetTypeMapper.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NJsonSchema;
using NJsonSchema.Generation.TypeMappers;

namespace Maomi.OpenScale.TypeMappers;

/// <summary>
/// DateTimeOffset 映射为毫秒时间戳字符串.
/// </summary>
public class DateTimeOffsetTypeMapper : ITypeMapper
{
    private static readonly string _example = DateTimeOffset.Now.ToUnixTimeMilliseconds().ToString();

    /// <inheritdoc/>
    Type ITypeMapper.MappedType => typeof(DateTimeOffset);

    /// <inheritdoc/>
    bool ITypeMapper.UseReference => false;

    /// <inheritdoc/>
    void ITypeMapper.GenerateSchema(JsonSchema schema, TypeMapperContext context)
    {
        schema.Type = JsonObjectType.String;
        schema.Format = JsonFormatStrings.Long;
        schema.Example = _example;
        schema.Minimum = 0;
    }
}
