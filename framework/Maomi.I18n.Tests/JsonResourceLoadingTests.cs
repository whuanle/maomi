using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Maomi.I18n.Tests;

/// <summary>验证 JSON 资源文件的编码兼容性和注册行为。</summary>
public sealed class JsonResourceLoadingTests : IDisposable
{
    private const string Language = "zh-CN";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

    /// <summary>文件和目录入口使用相同的解码、键名拼接和覆盖规则。</summary>
    /// <param name="encodingName">测试文件编码。</param>
    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-8-bom")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32")]
    [InlineData("utf-32BE")]
    public void AllEntrypointsPreserveEncodingAndKeys(string encodingName)
    {
        var encoding = encodingName switch
        {
            "utf-8" => new UTF8Encoding(false),
            "utf-8-bom" => Encoding.UTF8,
            _ => Encoding.GetEncoding(encodingName)
        };
        var directory = _root.CreateSubdirectory(typeof(JsonResourceLoadingTests).Assembly.GetName().Name!);
        var path = Path.Combine(directory.FullName, Language + ".json");
        File.WriteAllText(path, """{"购物车":{"名称":"商品🍎","列表":["一",null,"二",]},"重复":"旧","重复":"新",}""", encoding);

        Check(I18nHelper.CreateFactory().AddJsonFile(Language, path));
        Check(I18nHelper.CreateFactory().AddJsonFile<JsonResourceLoadingTests>(Language, path));
        Check(I18nHelper.CreateFactory().AddJsonDirectory(directory.FullName));
        Check(I18nHelper.CreateFactory().AddJsonDirectory<JsonResourceLoadingTests>(directory.FullName));
        Check(I18nHelper.CreateFactory().ParseDirectory(_root.FullName));

        static void Check(I18nResourceFactory factory)
        {
            var resource = Assert.Single(factory.Resources);
            Assert.Equal(Language, resource.SupportedCulture.Name);
            Assert.Equal("商品🍎", resource.Get(Language, "购物车:名称").Value);
            var empty = resource.Get(Language, "购物车:列表[1]");
            Assert.False(empty.ResourceNotFound);
            Assert.Equal(string.Empty, empty.Value);
            Assert.Equal("二", resource.Get(Language, "购物车:列表[2]").Value);
            Assert.Equal("新", resource.Get(Language, "重复").Value);
        }
    }

    /// <summary>空文件对象、整块和不满一块的数据都与公开读取结果一致。</summary>
    /// <param name="count">唯一键数量。</param>
    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(1016)]
    [InlineData(1017)]
    [InlineData(2040)]
    [InlineData(2041)]
    [InlineData(4100)]
    public void BlockBoundariesPreserveValuesAndOrder(int count)
    {
        var path = Path.Combine(_root.FullName, "blocks.json");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Enumerable.Range(0, count).ToDictionary(i => $"key{i}", i => i));
        File.WriteAllBytes(path, bytes);
        var expected = ReadJsonHelper.Read(new ReadOnlySequence<byte>(bytes), default);

        var factory = I18nHelper.CreateFactory().AddJsonFile<JsonResourceLoadingTests>(Language, path);
        var resource = Assert.Single(factory.Resources);
        Assert.Equal(
            expected.Select(x => (x.Key, x.Value.ToString()!)),
            resource.GetAllStrings(false).Select(x => (x.Name, x.Value)));
    }

    /// <summary>跨块重复键保留第一次出现的顺序和最后赋值，数字沿用当前区域格式。</summary>
    /// <param name="array">覆盖前的数组内容.</param>
    [Theory]
    [InlineData("[1]")]
    [InlineData("[null]")]
    public void OverwritesAcrossBlocksPreserveOrderAndFormatting(string array)
    {
        var path = Path.Combine(_root.FullName, "overwrites.json");
        var json = new StringBuilder($$"""{"a":{"b":"旧"},"data":{{array}},"flag":true,"empty":null,""");
        for (int i = 0; i < 3000; i++)
        {
            json.Append("\"flag\":false,");
        }

        json.Append(""" "a:b":12.5,"data[0]":"新"}""");
        File.WriteAllText(path, json.ToString());
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var factory = I18nHelper.CreateFactory().AddJsonFile(Language, path);
            var resource = Assert.Single(factory.Resources);
            string[] keys = ["a:b", "data[0]", "flag", "empty"];
            Assert.Equal(keys, resource.GetAllStrings(false).Select(x => x.Name));
            Assert.Equal("12,5", resource.Get(Language, "a:b").Value);
            Assert.Equal("新", resource.Get(Language, "data[0]").Value);
            Assert.Equal("False", resource.Get(Language, "flag").Value);
            Assert.Equal(string.Empty, resource.Get(Language, "empty").Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>数组 null 覆盖同名键时注册为空字符串，保留原键名和顺序。</summary>
    [Fact]
    public void ArrayNullOverwritesExistingValue()
    {
        var path = Path.Combine(_root.FullName, "null.json");
        File.WriteAllText(path, """{"data[0]":"旧","data":[null,[null]],"empty":null}""");
        var factory = I18nHelper.CreateFactory().AddJsonFile(Language, path);
        var resource = Assert.Single(factory.Resources);

        string[] keys = ["data[0]", "data[1][0]", "empty"];
        Assert.Equal(keys, resource.GetAllStrings(false).Select(x => x.Name));
        Assert.All(resource.GetAllStrings(false), x => Assert.Equal(string.Empty, x.Value));
        Assert.True(resource.Get(Language, "data[2]").ResourceNotFound);
    }

    /// <summary>公开读取保留数组 null，普通和泛型资源构造时才将其转换为空字符串。</summary>
    [Fact]
    public void ResourceConstructorsPreserveRawArrayNulls()
    {
        var json = new ReadOnlySequence<byte>("""[null,{"empty":null},"null"]"""u8.ToArray());
        var values = ReadJsonHelper.Read(json, default);
        Assert.Null(values["[0]"]);
        Assert.Equal(string.Empty, values["[1]:empty"]);

        var culture = CultureInfo.GetCultureInfo(Language);
        Check(new DictionaryResource(culture, values));
        Check(new DictionaryResource<JsonResourceLoadingTests>(culture, values, typeof(JsonResourceLoadingTests).Assembly));
        Assert.Null(values["[0]"]);

        static void Check(DictionaryResource resource)
        {
            var empty = resource.Get(Language, "[0]");
            Assert.False(empty.ResourceNotFound);
            Assert.Equal(string.Empty, empty.Value);
            Assert.Equal("null", resource.Get(Language, "[2]").Value);
        }
    }

    /// <summary>无效 UTF-8 字节仍由文本解码器替换。</summary>
    [Fact]
    public void InvalidUtf8InsideStringUsesReplacementCharacter()
    {
        var path = Path.Combine(_root.FullName, "invalid.json");
        File.WriteAllBytes(path, [.. "{\"name\":\""u8, 0xFF, .. "\"}"u8]);

        var factory = I18nHelper.CreateFactory().AddJsonFile(Language, path);
        Assert.Equal("\uFFFD", Assert.Single(factory.Resources).Get(Language, "name").Value);
    }

    /// <summary>空文件、损坏的 JSON 或重复的 BOM 不应注册资源。</summary>
    /// <param name="json">无效的文件内容。</param>
    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("\uFEFF")]
    [InlineData("\uFEFF\uFEFF{}")]
    public void InvalidJsonDoesNotRegisterResource(string json)
    {
        var path = Path.Combine(_root.FullName, "invalid.json");
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes(json));
        var factory = I18nHelper.CreateFactory();

        Assert.ThrowsAny<JsonException>(() => factory.AddJsonFile(Language, path));
        Assert.Empty(factory.Resources);
    }

    /// <inheritdoc/>
    public void Dispose() => _root.Delete(recursive: true);
}
