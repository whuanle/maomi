// <copyright file="I18NStringLocalizerHelper.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.Localization;

namespace Maomi.I18n;

/// <summary>
/// I18nStringLocalizer 帮助类.
/// </summary>
internal static class I18NStringLocalizerHelper
{
    /// <summary>依次查找当前语言的静态资源、容器资源，再按需回退到容器中的默认语言.</summary>
    /// <param name="staticResources">当前本地化器可见的静态资源.</param>
    /// <param name="serviceResources">静态资源未命中时才解析的容器资源.</param>
    /// <param name="language">当前语言.</param>
    /// <param name="defaultLanguage">默认语言.</param>
    /// <param name="name">资源键名.</param>
    /// <param name="format">是否调用了带参索引器.</param>
    /// <param name="arguments">格式化参数.</param>
    /// <returns>命中的翻译或标记为未命中的键名.</returns>
    internal static LocalizedString Find(
        IEnumerable<I18nResource> staticResources,
        Lazy<IReadOnlyList<I18nResource>> serviceResources,
        string language,
        string defaultLanguage,
        string name,
        bool format,
        object[] arguments)
    {
        var result = TryFind(staticResources, language, name, format, arguments)
            ?? TryFind(serviceResources.Value, language, name, format, arguments);

        if (result == null && defaultLanguage != language)
        {
            result = TryFind(serviceResources.Value, defaultLanguage, name, format, arguments);
        }

        if (result != null)
        {
            return result;
        }

        // 所有资源都未命中时才把键名当作格式字符串。
        var value = format && NeedsFormatting(name, arguments) ? string.Format(name, arguments) : name;
        return new LocalizedString(name, value, resourceNotFound: true);
    }

    /// <summary>纯文本可直接复用，转义花括号、非法模板和空参数引用交给 string.Format 处理.</summary>
    /// <param name="text">翻译或最终回退的键名.</param>
    /// <param name="arguments">格式化参数.</param>
    /// <returns>是否需要调用 string.Format.</returns>
    internal static bool NeedsFormatting(string text, object[] arguments)
    {
        return arguments == null || text.AsSpan().ContainsAny('{', '}');
    }

    /// <summary>只查找当前阶段的资源，未命中时返回 null，让调用方决定如何回退.</summary>
    /// <param name="resources">当前查找阶段的资源.</param>
    /// <param name="language">语言名称.</param>
    /// <param name="name">资源键名.</param>
    /// <param name="format">是否调用了带参索引器.</param>
    /// <param name="arguments">格式化参数.</param>
    /// <returns>命中的翻译，或 null.</returns>
    private static LocalizedString? TryFind(IEnumerable<I18nResource> resources, string language, string name, bool format, object[] arguments)
    {
        // 内置资源集合直接使用结构体枚举器，避免每次翻译都装箱。自定义集合仍按其枚举顺序查找。
        return resources switch
        {
            List<I18nResource> list when list.GetType() == typeof(List<I18nResource>) => FindFirst(list.GetEnumerator()),
            HashSet<I18nResource> set when set.GetType() == typeof(HashSet<I18nResource>) => FindFirst(set.GetEnumerator()),
            _ => FindFirst(resources.GetEnumerator())
        };

        LocalizedString? FindFirst<TEnumerator>(TEnumerator enumerator)
            where TEnumerator : IEnumerator<I18nResource>
        {
            using var iterator = enumerator;
            while (iterator.MoveNext())
            {
                var resource = iterator.Current;
                LocalizedString? result;

                if (resource is DictionaryResource { IsBuiltIn: true } dictionary)
                {
                    result = dictionary.TryGetValue(language, name, format, arguments);
                }
                else
                {
                    if (language != resource.SupportedCulture.Name)
                    {
                        continue;
                    }

                    result = format ? resource.Get(language, name, arguments) : resource.Get(language, name);
                }

                if (result is { ResourceNotFound: false })
                {
                    return result;
                }
            }

            return null;
        }
    }
}
