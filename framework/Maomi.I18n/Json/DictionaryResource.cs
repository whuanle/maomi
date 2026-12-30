// <copyright file="DictionaryResource.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.Localization;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Maomi.I18n;

/// <summary>
/// 字典存储多语言文件资源.
/// </summary>
public class DictionaryResource : I18nResource
{
    /// <inheritdoc/>
    public CultureInfo SupportedCulture => _cultureInfo;

    private readonly CultureInfo _cultureInfo;
    private readonly Dictionary<string, LocalizedString> _kvs;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryResource"/> class.
    /// </summary>
    /// <param name="cultureInfo"></param>
    /// <param name="kvs"></param>
    public DictionaryResource(CultureInfo cultureInfo, IReadOnlyDictionary<string, object> kvs)
    {
        _cultureInfo = cultureInfo;
        _kvs = kvs.ToDictionary(static x => x.Key, static x => Localize(x.Key, x.Value));
        IsBuiltIn = GetType() == typeof(DictionaryResource);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryResource"/> class from JSON entries.
    /// </summary>
    /// <param name="cultureInfo">资源语言.</param>
    /// <param name="entries">按文件顺序暂存的条目.</param>
    internal DictionaryResource(CultureInfo cultureInfo, JsonResourceBuffer entries)
    {
        _cultureInfo = cultureInfo;
        _kvs = entries.ToDictionary(Localize);
        IsBuiltIn = GetType() == typeof(DictionaryResource);
    }

    /// <summary>仅框架内置的具体字典类型可跳过公开 Get，派生类可能重写查找行为.</summary>
    internal bool IsBuiltIn { get; init; }

    /// <summary>泛型资源的所属程序集在构造时确定，公开和内部查询使用相同的校验结果.</summary>
    internal bool AssemblyMismatch { get; init; }

    /// <inheritdoc/>
    public virtual LocalizedString Get(string culture, string name)
    {
        return TryGetValue(culture, name, format: false, Array.Empty<object>())
            ?? new LocalizedString(name, name, resourceNotFound: true);
    }

    /// <inheritdoc/>
    public virtual LocalizedString Get(string culture, string name, params object[] arguments)
    {
        return TryGetValue(culture, name, format: true, arguments)
            ?? new LocalizedString(name, name, resourceNotFound: true);
    }

    /// <inheritdoc/>
    public virtual IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        return _kvs.Values;
    }

    /// <summary>按语言和键名查找，未命中或无需格式化时不创建新对象.</summary>
    /// <param name="culture">语言名称.</param>
    /// <param name="name">资源键名.</param>
    /// <param name="format">是否调用了带参索引器.</param>
    /// <param name="arguments">格式化参数.</param>
    /// <returns>命中的翻译，或 null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal LocalizedString? TryGetValue(string culture, string name, bool format, object[] arguments)
    {
        if (AssemblyMismatch || culture != _cultureInfo.Name || !_kvs.TryGetValue(name, out var value))
        {
            return null;
        }

        if (!format || !I18NStringLocalizerHelper.NeedsFormatting(value.Value, arguments))
        {
            return value;
        }

        return new LocalizedString(name, string.Format(value.Value, arguments));
    }

    private static LocalizedString Localize(string key, object? value)
    {
        return new LocalizedString(key, value is null ? string.Empty : value.ToString()!);
    }
}
