// <copyright file="HttpStringLocalizerFactory.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using Microsoft.Extensions.Localization;

namespace Maomi.I18n;

/// <summary>确保 MVC 缓存的本地化器在使用时才解析当前请求的服务.</summary>
internal sealed class HttpStringLocalizerFactory(IHttpContextAccessor accessor, IServiceScopeFactory scopeFactory) : IStringLocalizerFactory
{
    /// <inheritdoc/>
    public IStringLocalizer Create(Type resourceSource)
    {
        ArgumentNullException.ThrowIfNull(resourceSource);
        return new RequestLocalizer(accessor, scopeFactory, typeof(IStringLocalizer<>).MakeGenericType(resourceSource));
    }

    /// <inheritdoc/>
    public IStringLocalizer Create(string baseName, string location)
    {
        return new RequestLocalizer(accessor, scopeFactory, typeof(IStringLocalizer));
    }

    private sealed class RequestLocalizer(IHttpContextAccessor accessor, IServiceScopeFactory scopeFactory, Type serviceType) : IStringLocalizer
    {
        public LocalizedString this[string name]
        {
            get
            {
                using var scope = GetServices(out var services);
                return Resolve(services)[name];
            }
        }

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                using var scope = GetServices(out var services);
                return Resolve(services)[name, arguments];
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        {
            // 请求外的临时作用域需覆盖完整枚举过程。
            using var scope = GetServices(out var services);
            foreach (var item in Resolve(services).GetAllStrings(includeParentCultures))
            {
                yield return item;
            }
        }

        // 请求作用域由 ASP.NET Core 释放，仅在请求外返回需要自行释放的作用域。
        private IServiceScope? GetServices(out IServiceProvider services)
        {
            if (accessor.HttpContext?.RequestServices is { } requestServices)
            {
                services = requestServices;
                return null;
            }

            var scope = scopeFactory.CreateScope();
            services = scope.ServiceProvider;
            return scope;
        }

        private IStringLocalizer Resolve(IServiceProvider services)
        {
            return (IStringLocalizer)services.GetRequiredService(serviceType);
        }
    }
}
