// <copyright file="GuidTypeMapper.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using NJsonSchema;
using NJsonSchema.Generation.TypeMappers;

namespace Maomi.OpenScale.TypeMappers;

/// <summary>
/// Guid 映射为 uuid 字符串.
/// </summary>
public class GuidTypeMapper : ITypeMapper
{
    /// <inheritdoc/>
    Type ITypeMapper.MappedType => typeof(Guid);

    /// <inheritdoc/>
    bool ITypeMapper.UseReference => false;

    /// <inheritdoc/>
    void ITypeMapper.GenerateSchema(JsonSchema schema, TypeMapperContext context)
    {
        schema.Type = JsonObjectType.String;
        schema.Format = "uuid";
    }
}
