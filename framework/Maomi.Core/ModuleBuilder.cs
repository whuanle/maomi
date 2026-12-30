// <copyright file="ModuleBuilder.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

#pragma warning disable CS1591
#pragma warning disable SA1401
#pragma warning disable SA1600

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Maomi;

/// <summary>
/// 模块构建服务.
/// </summary>
/// <remarks>直接创建构建器时，请在完成模块构建和扫描后释放它，以释放临时容器及其创建的服务.</remarks>
public partial class ModuleBuilder : IDisposable
{
    protected readonly ModuleBuilderParamters _modulerParamters;
    protected readonly IServiceCollection _services;
    protected readonly IServiceProvider _serviceProvider;
    protected readonly DefaultServiceContext _serviceContext;

    // 已经初始化的模块
    protected readonly HashSet<Type> _initializedModules = new();

    // 已经初始化的程序集
    protected readonly HashSet<Assembly> _initializedAssemblys = new();

    // 所有模块类实例
    protected readonly HashSet<IModule> _moduleInstances = new();

    // ModuleCore 模块类实例
    protected readonly HashSet<ModuleCore> _moduleCoreInstances = new();

    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleBuilder"/> class.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="modulerParamters"></param>
    public ModuleBuilder(IServiceCollection services, ModuleBuilderParamters modulerParamters)
    {
        _services = services;
        _modulerParamters = modulerParamters;

        foreach (var module in _modulerParamters.ModuleTypes)
        {
            _services.AddSingleton(module);
        }

        var provider = _services.BuildServiceProvider();
        _serviceProvider = provider;
        try
        {
            _serviceContext = new DefaultServiceContext(_services, provider.GetService<IConfiguration>()!);

            // 将程序集模块添加到上下文中
            foreach (var moduleType in _modulerParamters.ModuleTypes)
            {
                _serviceContext.AddModule(new ModuleRecord
                {
                    Type = moduleType,
                    Assembly = moduleType.Assembly
                });
            }
        }
        catch
        {
            // 构造失败时，调用方尚未取得构建器，无法通过 using 释放容器。
            provider.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleBuilder"/> class.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="options"></param>
    /// <param name="rootModuleType"></param>
    public ModuleBuilder(IServiceCollection services, ModuleOptions options, Type rootModuleType)
        : this(services, new ModuleBuilderParamters(options, rootModuleType))
    {
    }

    /// <summary>
    /// 构建模块.
    /// </summary>
    public virtual void Build()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var customModuleTypes = _modulerParamters.CustomModuleTypes;
        var rootModuleNode = _modulerParamters.RootModuleNode;

        // 开始初始化模块依赖树
        InstantiationModuleTree(rootModuleNode);

        // 首先实例化程序集中的模块类
        foreach (var moduleType in customModuleTypes)
        {
            if (_initializedModules.Contains(moduleType))
            {
                continue;
            }

            InstantiationModule(moduleType);
            _initializedModules.Add(moduleType);
        }

        foreach (var module in _moduleInstances)
        {
            if (module is ModuleCore moduleCore)
            {
                _moduleCoreInstances.Add(moduleCore);
            }
        }

        // 扫描模块树中的程序集
        ScanServiceFromModuleTree(rootModuleNode);

        // 首先扫描程序集中的类型
        foreach (var moduleType in customModuleTypes)
        {
            if (_initializedAssemblys.Contains(moduleType.Assembly))
            {
                continue;
            }

            ScanServiceFromAssembly(moduleType.Assembly);
            _initializedAssemblys.Add(moduleType.Assembly);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 释放模块初始化使用的临时容器.
    /// </summary>
    /// <param name="disposing">是否释放托管资源.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            ((IDisposable)_serviceProvider).Dispose();
        }
    }

    /// <summary>
    /// 实例化模块树.
    /// </summary>
    /// <param name="currentNode"></param>
    protected virtual void InstantiationModuleTree(ModuleNode currentNode)
    {
        foreach (var childNode in currentNode.Childs)
        {
            if (_initializedModules.Contains(childNode.ModuleType))
            {
                continue;
            }

            InstantiationModuleTree(childNode);
        }

        InstantiationModule(currentNode.ModuleType);
    }

    /// <summary>
    /// 从模块树中扫描程序集.
    /// </summary>
    /// <param name="currentNode"></param>
    protected virtual void ScanServiceFromModuleTree(ModuleNode currentNode)
    {
        foreach (var childNode in currentNode.Childs)
        {
            ScanServiceFromModuleTree(childNode);
        }

        // 跳过重复扫描的程序集
        if (_initializedAssemblys.Contains(currentNode.ModuleType.Assembly))
        {
            return;
        }

        ScanServiceFromAssembly(currentNode.ModuleType.Assembly);
        _initializedAssemblys.Add(currentNode.ModuleType.Assembly);
    }

    /// <summary>
    /// 实例化模块类.
    /// </summary>
    /// <param name="moduleType"></param>
    protected virtual void InstantiationModule(Type moduleType)
    {
        // 实例化此模块
        var module = (IModule)_serviceProvider.GetRequiredService(moduleType);
        module.ConfigureServices(_serviceContext);
        _moduleInstances.Add(module);
        _initializedModules.Add(moduleType);
    }

    /// <summary>
    /// 扫描此模块（程序集）中需要依赖注入的服务.
    /// </summary>
    /// <param name="assembly"></param>
    protected virtual void ScanServiceFromAssembly(Assembly assembly)
    {
        // 只扫描可实例化的类，不扫描静态类、接口、抽象类、嵌套类、非公开类等
        foreach (var currentType in _modulerParamters.GetTypesForScan(assembly))
        {
            if (!currentType.IsClass || currentType.IsAbstract || currentType.IsNestedPublic)
            {
                continue;
            }

            foreach (var filter in _moduleCoreInstances)
            {
                filter.TypeFilter(_serviceContext, currentType);
            }

            if (currentType.IsAssignableTo(typeof(IModule)))
            {
                continue;
            }

            // 只实例化注入特性，多个派生特性并存时仍取第一个。
            var attributes = currentType.GetCustomAttributes(typeof(InjectOnAttribute), inherit: true);
            if (attributes.Length == 0)
            {
                continue;
            }

            var inject = (InjectOnAttribute)attributes[0];

            // 显式列表只注册指定类型，Own 可以额外追加自身。
            if (inject.Scheme == InjectScheme.Some)
            {
                var serviceTypes = inject.ServiceTypes ?? Array.Empty<Type>();
                foreach (var serviceType in serviceTypes)
                {
                    RegisterService(inject, serviceType, currentType);
                }

                if (inject.Own && !serviceTypes.Contains(currentType))
                {
                    RegisterService(inject, currentType, currentType);
                }

                continue;
            }

            bool hasCandidate = false;
            var filteredTypes = _modulerParamters.Options.FilterServiceTypes;
            if (inject.Scheme is InjectScheme.OnlyInterfaces or InjectScheme.Any)
            {
                foreach (var interfaceType in currentType.GetInterfaces())
                {
                    if (!filteredTypes.Contains(interfaceType))
                    {
                        RegisterService(inject, interfaceType, currentType);
                        hasCandidate = true;
                    }
                }
            }

            if (inject.Scheme is InjectScheme.OnlyBaseClass or InjectScheme.Any)
            {
                var baseType = currentType.BaseType;
                if (baseType != null && baseType != typeof(object) && !filteredTypes.Contains(baseType))
                {
                    RegisterService(inject, baseType, currentType);
                    hasCandidate = true;
                }
            }

            // 自动注册没有可用候选时保留自身兜底，None 仅在 Own 为 true 时注册自身。
            if (inject.Own || (inject.Scheme != InjectScheme.None && !hasCandidate))
            {
                RegisterService(inject, currentType, currentType);
            }
        }
    }

    /// <summary>
    /// 注册服务.
    /// </summary>
    /// <param name="injectOnAttribute"></param>
    /// <param name="serviceType"></param>
    /// <param name="implementationType"></param>
    protected virtual void RegisterService(InjectOnAttribute injectOnAttribute, Type serviceType, Type implementationType)
    {
        if (injectOnAttribute.ServiceKey != null)
        {
            AddKeyedService(injectOnAttribute.Lifetime, injectOnAttribute.ServiceKey, serviceType, implementationType);
        }
        else
        {
            AddService(injectOnAttribute.Lifetime, serviceType, implementationType);
        }
    }

    /// <summary>
    /// 注册服务.
    /// </summary>
    /// <param name="lifetime"></param>
    /// <param name="serviceType"></param>
    /// <param name="implementationType"></param>
    protected virtual void AddService(ServiceLifetime lifetime, Type serviceType, Type implementationType)
    {
        switch (lifetime)
        {
            case ServiceLifetime.Transient: _services.AddTransient(serviceType, implementationType); break;
            case ServiceLifetime.Scoped: _services.AddScoped(serviceType, implementationType); break;
            case ServiceLifetime.Singleton: _services.AddSingleton(serviceType, implementationType); break;
        }
    }

    /// <summary>
    /// 注册服务.
    /// </summary>
    /// <param name="lifetime"></param>
    /// <param name="key"></param>
    /// <param name="serviceType"></param>
    /// <param name="implementationType"></param>
    protected virtual void AddKeyedService(ServiceLifetime lifetime, object key, Type serviceType, Type implementationType)
    {
#if NET8_0_OR_GREATER
        switch (lifetime)
        {
            case ServiceLifetime.Transient: _services.AddKeyedTransient(serviceKey: key, serviceType: serviceType, implementationType: implementationType); break;
            case ServiceLifetime.Scoped: _services.AddKeyedScoped(serviceKey: key, serviceType: serviceType, implementationType: implementationType); break;
            case ServiceLifetime.Singleton: _services.AddKeyedSingleton(serviceKey: key, serviceType: serviceType, implementationType: implementationType); break;
        }
#endif
    }
}