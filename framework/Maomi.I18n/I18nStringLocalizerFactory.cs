// <copyright file="I18nStringLocalizerFactory.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Maomi.I18n;

/// <summary>
/// 表示创建<see cref="IStringLocalizer"/> 实例的工厂.
/// </summary>
public class I18nStringLocalizerFactory : IStringLocalizerFactory
{
    private readonly IServiceProvider? _services;
    private readonly IServiceScopeFactory? _serviceScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="I18nStringLocalizerFactory"/> class.
    /// </summary>
    /// <param name="serviceScope">手动构造时用于创建临时作用域的工厂。要复用当前作用域，请通过 DI 解析本地化工厂.</param>
    public I18nStringLocalizerFactory(IServiceScopeFactory serviceScope)
    {
        ArgumentNullException.ThrowIfNull(serviceScope);
        _serviceScope = serviceScope;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="I18nStringLocalizerFactory"/> class.
    /// </summary>
    /// <param name="services">当前作用域的服务提供器.</param>
    internal I18nStringLocalizerFactory(IServiceProvider services)
    {
        _services = services;
    }

    /// <inheritdoc/>
    public IStringLocalizer Create(Type resourceSource)
    {
        ArgumentNullException.ThrowIfNull(resourceSource);
        return Resolve(typeof(IStringLocalizer<>).MakeGenericType(resourceSource));
    }

    /// <inheritdoc/>
    public IStringLocalizer Create(string baseName, string location)
    {
        return Resolve(typeof(IStringLocalizer));
    }

    private IStringLocalizer Resolve(Type serviceType)
    {
        return _services != null
            ? (IStringLocalizer)_services.GetRequiredService(serviceType)
            : new TemporaryScopeLocalizer(_serviceScope!, serviceType);
    }

    // 旧构造函数只提供作用域工厂，无法获知调用方的作用域。临时作用域必须覆盖实际查询和枚举。
    private sealed class TemporaryScopeLocalizer(IServiceScopeFactory scopeFactory, Type serviceType) : IStringLocalizer
    {
        public LocalizedString this[string name]
        {
            get
            {
                using var scope = scopeFactory.CreateScope();
                return Resolve(scope)[name];
            }
        }

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                using var scope = scopeFactory.CreateScope();
                return Resolve(scope)[name, arguments];
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        {
            using var scope = scopeFactory.CreateScope();
            foreach (var item in Resolve(scope).GetAllStrings(includeParentCultures))
            {
                yield return item;
            }
        }

        private IStringLocalizer Resolve(IServiceScope scope)
        {
            return (IStringLocalizer)scope.ServiceProvider.GetRequiredService(serviceType);
        }
    }
}
