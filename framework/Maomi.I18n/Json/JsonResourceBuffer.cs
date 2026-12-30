// <copyright file="JsonResourceBuffer.cs" company="Maomi">
// Copyright (c) Maomi. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// Github link: https://github.com/whuanle/maomi
// </copyright>

namespace Maomi.I18n;

/// <summary>按解析顺序暂存一个文件的键值对，避免扩容时复制已解析的条目.</summary>
internal sealed class JsonResourceBuffer
{
    private const int MaxBlockSize = 1024;
    private readonly List<KeyValuePair<string, object?>[]> _blocks = new();
    private KeyValuePair<string, object?>[] _current = [];
    private int _index;
    private int _count;

    /// <summary>追加条目，当前块写满后才分配下一块.</summary>
    /// <param name="key">完整资源键.</param>
    /// <param name="value">原始值.</param>
    internal void Add(string key, object? value)
    {
        if (_index == _current.Length)
        {
            int size = Math.Clamp(_current.Length * 2, 8, MaxBlockSize);
            _current = new KeyValuePair<string, object?>[size];
            _blocks.Add(_current);
            _index = 0;
        }

        _current[_index++] = new(key, value);
        _count++;
    }

    /// <summary>按条目数预分配字典并按文件顺序写入.</summary>
    /// <typeparam name="T">字典值类型.</typeparam>
    /// <param name="convert">键值转换函数.</param>
    /// <returns>保留每个键最后一次赋值的字典.</returns>
    internal Dictionary<string, T> ToDictionary<T>(Func<string, object?, T> convert)
    {
        var result = new Dictionary<string, T>(_count);
        foreach (var block in _blocks)
        {
            int length = block == _current ? _index : block.Length;
            foreach (var entry in block.AsSpan(0, length))
            {
                result[entry.Key] = convert(entry.Key, entry.Value);
            }
        }

        // 嵌套路径和显式键可能相同，按最后一次赋值覆盖并释放多余容量。
        if (result.Count != _count)
        {
            result.TrimExcess();
        }

        return result;
    }
}
