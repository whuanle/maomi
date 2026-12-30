using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Maomi.I18n.Tests;

/// <summary>验证嵌套 JSON 键的解码和拼接规则。</summary>
public sealed class ReadJsonHelperTests
{
    /// <summary>属性名可以跨段，分段位置也可以落在多字节字符或转义序列中间。</summary>
    [Fact]
    public void NestedKeysDecodeAcrossSegmentBoundaries()
    {
        var bytes = """{"菜单":[{"商品🍎":{"\u540D\"称\\\uD83D\uDE00":"内容",}}]}"""u8.ToArray();
        var options = new JsonReaderOptions { AllowTrailingCommas = true };
        for (int i = 1; i < bytes.Length; i++)
        {
            var first = new Segment(bytes.AsMemory(0, i));
            var last = first.Append(bytes.AsMemory(i));
            var input = new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);

            var entry = Assert.Single(ReadJsonHelper.Read(input, options));
            Assert.Equal("菜单[0]:商品🍎:名\"称\\😀", entry.Key);
            Assert.Equal("内容", entry.Value);
        }
    }

    /// <summary>空键、大小写和扁平键与嵌套键的覆盖规则保持不变。</summary>
    [Fact]
    public void NestedKeysPreserveSeparatorsAndLastValue()
    {
        var json = """{"":{"":"空"},"a:b":1,"a":{"\u0062":2,"B":3},"a:c:d":4,"a:c":{"d":5}}"""u8.ToArray();
        var map = ReadJsonHelper.Read(new ReadOnlySequence<byte>(json), default);

        Assert.Equal(4, map.Count);
        Assert.Equal("空", map[":"]);
        Assert.Equal(2d, map["a:b"]);
        Assert.Equal(3d, map["a:B"]);
        Assert.Equal(5d, map["a:c:d"]);
    }

    /// <summary>短键和长键只拼接解码后实际写入的字符。</summary>
    /// <param name="byteLength">转义前保存在 JSON 文件中的属性名字节数。</param>
    [Theory]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(8192)]
    public void NestedKeysUseDecodedLength(int byteLength)
    {
        var prefix = new string('x', byteLength - 6);
        var json = Encoding.UTF8.GetBytes("{\"root\":{\"" + prefix + "\\u6587\":true}}");
        var entry = Assert.Single(ReadJsonHelper.Read(new ReadOnlySequence<byte>(json), default));

        Assert.Equal("root:" + prefix + "文", entry.Key);
        Assert.Equal(true, entry.Value);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory) => Memory = memory;

        public Segment Append(ReadOnlyMemory<byte> memory)
        {
            var segment = new Segment(memory) { RunningIndex = RunningIndex + Memory.Length };
            Next = segment;
            return segment;
        }
    }
}
