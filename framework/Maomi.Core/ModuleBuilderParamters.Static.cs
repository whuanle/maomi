// <copyright file="ModuleBuilderParamters.Static.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

using System.Reflection;

namespace Maomi;

/// <summary>
/// 模块构建器参数.
/// </summary>
public class ModuleBuilderParamters
{
    private readonly ModuleOptions _options;
    private readonly ModuleNode _rootModuleNode;
    private readonly HashSet<Type> _moduleTypes = new();
    private readonly HashSet<Type> _customModuleTypes = new();
    private readonly Dictionary<Assembly, Type[]>? _discoveredTypes;

    /// <summary>
    /// 初始化配置.
    /// </summary>
    public ModuleOptions Options => _options;

    /// <summary>
    /// 模块依赖树.
    /// </summary>
    public ModuleNode RootModuleNode => _rootModuleNode;

    /// <summary>
    /// 所有模块类.
    /// </summary>
    public HashSet<Type> ModuleTypes => _moduleTypes;

    /// <summary>
    /// 自定义的模块类.
    /// </summary>
    public HashSet<Type> CustomModuleTypes => _customModuleTypes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleBuilderParamters"/> class.
    /// </summary>
    /// <param name="options"></param>
    /// <param name="rootModuleType"></param>
    public ModuleBuilderParamters(ModuleOptions options, Type rootModuleType)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _rootModuleNode = new ModuleNode(rootModuleType);

        // 构建模块依赖树
        BuildModuleTree(_moduleTypes, _rootModuleNode);

        // 显式选入的模块与特性依赖共用模块树，无需扫描程序集来查找入口。
        if (options.AdditionalModules != null)
        {
            foreach (var moduleType in options.AdditionalModules)
            {
                if (!_moduleTypes.Contains(moduleType))
                {
                    AddDependency(_moduleTypes, _rootModuleNode, moduleType);
                }
            }
        }

        if (options.CustomAssembies.Count > 0)
        {
            _discoveredTypes = new Dictionary<Assembly, Type[]>();
            ImportModulesFromAssemblies(_customModuleTypes, options.CustomAssembies, _discoveredTypes);
            _customModuleTypes.ExceptWith(_moduleTypes);
            _moduleTypes.UnionWith(_customModuleTypes);
        }
    }

    /// <summary>
    /// 从程序集中导入模块类.
    /// </summary>
    /// <param name="moduleTypes"></param>
    /// <param name="assemblies"></param>
    public static void ImportModulesFromAssemblies(HashSet<Type> moduleTypes, IEnumerable<Assembly> assemblies)
    {
        ImportModulesFromAssemblies(moduleTypes, assemblies, null);
    }

    /// <summary>
    /// 构建模块依赖树.
    /// </summary>
    /// <param name="moduleTypes">已记录的模块.</param>
    /// <param name="parentModuleNode">父节点.</param>
    public static void BuildModuleTree(HashSet<Type> moduleTypes, ModuleNode parentModuleNode)
    {
        if (!moduleTypes.Add(parentModuleNode.ModuleType))
        {
            return;
        }

        foreach (var module in parentModuleNode.ModuleType.GetCustomAttributes<InjectModuleAttribute>(inherit: false))
        {
            AddDependency(moduleTypes, parentModuleNode, module.ModuleType);
        }
    }

    /// <summary>
    /// 从程序集中获取模块类.
    /// </summary>
    /// <param name="assembly"></param>
    /// <returns>模块类<see cref="IModule"/>.</returns>
    public static Type? FindModuleFromModule(Assembly assembly)
    {
        return FindModule(assembly.GetTypes());
    }

    /// <summary>服务扫描复用本次发现模块时读取的类型列表.</summary>
    /// <param name="assembly">待扫描的程序集.</param>
    /// <returns>程序集的类型列表.</returns>
    internal Type[] GetTypesForScan(Assembly assembly)
    {
        return _discoveredTypes != null && _discoveredTypes.TryGetValue(assembly, out var types)
            ? types
            : assembly.GetTypes();
    }

    private static void ImportModulesFromAssemblies(
        HashSet<Type> moduleTypes,
        IEnumerable<Assembly> assemblies,
        Dictionary<Assembly, Type[]>? discoveredTypes)
    {
        var visited = new HashSet<Assembly>();
        foreach (var moduleType in moduleTypes)
        {
            visited.Add(moduleType.Assembly);
        }

        foreach (var assembly in assemblies)
        {
            if (!visited.Add(assembly))
            {
                continue;
            }

            var types = assembly.GetTypes();
            var moduleType = FindModule(types);
            if (moduleType == null)
            {
                continue;
            }

            moduleTypes.Add(moduleType);

            // 动态程序集在模块配置期间仍可能生成新类型。
            if (discoveredTypes != null && !assembly.IsDynamic)
            {
                discoveredTypes.Add(assembly, types);
            }
        }
    }

    private static void AddDependency(HashSet<Type> moduleTypes, ModuleNode parentModuleNode, Type dependency)
    {
        if (dependency == null || !dependency.IsClass || dependency.IsAbstract
            || dependency.ContainsGenericParameters || !typeof(IModule).IsAssignableFrom(dependency))
        {
            throw new InvalidOperationException(
                $"Module '{parentModuleNode.ModuleType}' declares invalid dependency '{dependency?.ToString() ?? "null"}'. " +
                $"A module must be a non-abstract class implementing {nameof(IModule)} with no unbound generic parameters.");
        }

        var moduleNode = new ModuleNode(dependency, parentModuleNode);
        if (parentModuleNode.ContainsTree(moduleNode))
        {
            throw new InvalidOperationException($"Loop dependent reference or duplicate reference detected.{dependency.Name} -> {parentModuleNode.ModuleType.Name} -> {dependency.Name}.");
        }

        if (parentModuleNode.Childs.Add(moduleNode))
        {
            BuildModuleTree(moduleTypes, moduleNode);
        }
    }

    private static Type? FindModule(Type[] types)
    {
        foreach (var type in types)
        {
            if (!type.IsClass || type.IsAbstract)
            {
                continue;
            }

            if (typeof(IModule).IsAssignableFrom(type))
            {
                return type;
            }
        }

        return null;
    }
}