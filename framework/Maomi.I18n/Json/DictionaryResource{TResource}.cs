// <copyright file="DictionaryResource{TResource}.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.Localization;
using System.Globalization;
using System.Reflection;

namespace Maomi.I18n;

/// <summary>
/// 字典存储多语言文件资源.
/// </summary>
/// <typeparam name="TResource">类型.</typeparam>
public class DictionaryResource<TResource> : DictionaryResource, I18nResource<TResource>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryResource{TResource}"/> class.
    /// </summary>
    /// <param name="cultureInfo"></param>
    /// <param name="kvs"></param>
    /// <param name="assembly"></param>
    public DictionaryResource(CultureInfo cultureInfo, IReadOnlyDictionary<string, object> kvs, Assembly assembly)
        : base(cultureInfo, kvs)
    {
        IsBuiltIn = GetType() == typeof(DictionaryResource<TResource>);
        AssemblyMismatch = typeof(TResource).Assembly != assembly;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryResource{TResource}"/> class from JSON entries.
    /// </summary>
    /// <param name="cultureInfo">资源语言.</param>
    /// <param name="entries">按文件顺序暂存的条目.</param>
    /// <param name="assembly">资源所属程序集.</param>
    internal DictionaryResource(CultureInfo cultureInfo, JsonResourceBuffer entries, Assembly assembly)
        : base(cultureInfo, entries)
    {
        IsBuiltIn = GetType() == typeof(DictionaryResource<TResource>);
        AssemblyMismatch = typeof(TResource).Assembly != assembly;
    }

    /// <inheritdoc/>
    public override LocalizedString Get(string culture, string name)
    {
        return base.Get(culture, name);
    }

    /// <inheritdoc/>
    public override LocalizedString Get(string culture, string name, params object[] arguments)
    {
        return base.Get(culture, name, arguments);
    }
}
