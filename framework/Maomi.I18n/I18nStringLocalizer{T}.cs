// <copyright file="I18nStringLocalizer{T}.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Maomi.I18n;

/// <summary>
/// 表示提供本地化字符串的服务.
/// </summary>
/// <typeparam name="T">类型.</typeparam>
public class I18nStringLocalizer<T> : IStringLocalizer<T>
{
    private const int LanguageIndexThreshold = 32;

    private readonly IServiceProvider _serviceProvider;
    private readonly I18nContext _context;
    private readonly LocalizationOptions _localizationOptions;
    private readonly I18nResourceFactory _resourceFactory;
    private readonly Lazy<IReadOnlyList<I18nResource>> _iocLocalizerResources;
    private readonly Lazy<List<I18nResource>> _staticLocalizerResources;
    private LanguageIndex? _languageIndex;

    /// <summary>
    /// Initializes a new instance of the <see cref="I18nStringLocalizer{T}"/> class.
    /// </summary>
    /// <param name="context"></param>
    /// <param name="resourceFactory"></param>
    /// <param name="serviceProvider"></param>
    /// <param name="localizationOptions"></param>
    public I18nStringLocalizer(I18nContext context, I18nResourceFactory resourceFactory, IServiceProvider serviceProvider, LocalizationOptions localizationOptions)
    {
        _context = context;
        _resourceFactory = resourceFactory;
        _serviceProvider = serviceProvider;
        _localizationOptions = localizationOptions;

        _iocLocalizerResources = new Lazy<IReadOnlyList<I18nResource>>(() =>
        {
            List<I18nResource> resources = new();
            foreach (var serviceType in _resourceFactory.ServiceResources)
            {
                if (!serviceType.IsGenericType || serviceType.GenericTypeArguments[0].Assembly != typeof(T).Assembly)
                {
                    continue;
                }

                var resource = _serviceProvider.GetRequiredService(serviceType) as I18nResource;
                if (resource == null)
                {
                    continue;
                }

                resources.Add(resource);
            }

            return resources;
        });

        _staticLocalizerResources = new Lazy<List<I18nResource>>(() =>
        {
            List<I18nResource> resources = new();
            foreach (var resource in _resourceFactory.Resources)
            {
                if (!resource.GetType().IsGenericType || resource.GetType().GenericTypeArguments[0].Assembly != typeof(T).Assembly)
                {
                    continue;
                }

                resources.Add(resource);
            }

            return resources;
        });
    }

    /// <inheritdoc/>
    public LocalizedString this[string name] => Find(name, format: false, Array.Empty<object>());

    /// <inheritdoc/>
    public LocalizedString this[string name, params object[] arguments] => Find(name, format: true, arguments);

    /// <inheritdoc/>
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        foreach (var serviceType in _resourceFactory.ServiceResources)
        {
            var resource = _serviceProvider.GetRequiredService(serviceType) as I18nResource;
            if (resource == null)
            {
                continue;
            }

            foreach (var item in resource.GetAllStrings(includeParentCultures))
            {
                yield return item;
            }
        }

        foreach (var resource in _resourceFactory.Resources)
        {
            foreach (var item in resource.GetAllStrings(includeParentCultures))
            {
                yield return item;
            }
        }
    }

    private static LanguageIndex CreateLanguageIndex(List<I18nResource> resources, string language)
    {
        string? firstLanguage = null;
        var multipleLanguages = false;
        var count = 0;
        foreach (var resource in resources)
        {
            // 自定义资源或 CultureInfo 派生类可能动态改变支持的语言。
            if (resource is not DictionaryResource { IsBuiltIn: true } dictionary
                || dictionary.SupportedCulture?.GetType() != typeof(CultureInfo))
            {
                return LanguageIndex.Disabled;
            }

            var name = dictionary.SupportedCulture.Name;
            firstLanguage ??= name;
            multipleLanguages |= name != firstLanguage;
            if (name == language)
            {
                count++;
            }
        }

        if (!multipleLanguages)
        {
            return LanguageIndex.Disabled;
        }

        var matches = new List<I18nResource>(count);
        foreach (DictionaryResource resource in resources)
        {
            if (resource.SupportedCulture.Name == language)
            {
                matches.Add(resource);
            }
        }

        return new LanguageIndex(language, matches);
    }

    private LocalizedString Find(string name, bool format, object[] arguments)
    {
        var resources = _staticLocalizerResources.Value;
        var language = _context.Culture.Name;
        if (resources.Count >= LanguageIndexThreshold)
        {
            var index = Volatile.Read(ref _languageIndex);
            if (index == null)
            {
                // 并发首次查询可能使用不同语言，语言与资源列表必须一起发布。
                var candidate = CreateLanguageIndex(resources, language);
                index = Interlocked.CompareExchange(ref _languageIndex, candidate, null) ?? candidate;
            }

            // 每个实例只索引一种语言，切换语言后仍能查询原始列表。
            if (index.Language == language)
            {
                resources = index.Resources;
            }
        }

        return I18NStringLocalizerHelper.Find(
            resources,
            _iocLocalizerResources,
            language,
            _localizationOptions.DefaultLanguage,
            name,
            format,
            arguments);
    }

    private sealed class LanguageIndex(string? language, List<I18nResource> resources)
    {
        public static readonly LanguageIndex Disabled = new(null, new List<I18nResource>());

        public string? Language { get; } = language;

        public List<I18nResource> Resources { get; } = resources;
    }
}
