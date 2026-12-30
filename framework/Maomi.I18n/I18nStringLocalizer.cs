// <copyright file="I18nStringLocalizer.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Maomi.I18n;

/// <summary>
/// 表示提供本地化字符串的服务.
/// </summary>
public class I18nStringLocalizer : IStringLocalizer
{
    private readonly IServiceProvider _serviceProvider;
    private readonly I18nContext _context;
    private readonly LocalizationOptions _localizationOptions;
    private readonly I18nResourceFactory _resourceFactory;
    private readonly Lazy<IReadOnlyList<I18nResource>> _iocLocalizerResources;

    /// <summary>
    /// Initializes a new instance of the <see cref="I18nStringLocalizer"/> class.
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

        // 从容器中取出
        _iocLocalizerResources = new Lazy<IReadOnlyList<I18nResource>>(() =>
        {
            List<I18nResource> resources = new();
            foreach (var serviceType in _resourceFactory.ServiceResources)
            {
                var resource = _serviceProvider.GetRequiredService(serviceType) as I18nResource;
                if (resource == null)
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
        foreach (var resource in _iocLocalizerResources.Value)
        {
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

    private LocalizedString Find(string name, bool format, object[] arguments)
    {
        return I18NStringLocalizerHelper.Find(
            _resourceFactory.Resources,
            _iocLocalizerResources,
            _context.Culture.Name,
            _localizationOptions.DefaultLanguage,
            name,
            format,
            arguments);
    }
}
