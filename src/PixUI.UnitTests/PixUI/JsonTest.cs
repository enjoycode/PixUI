using System.Text.Json;
using NUnit.Framework;
using PixUI.Live.Json;

namespace PixUI.UnitTests;

public class JsonTest
{
    // 镜像 PixUI.Live.Json 中 JsonExtensions(internal)注册的转换器集合,供测试显式指定序列化器
    private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions()
    {
        Converters =
        {
            new ColorJsonConverter(),
            new EdgeInsetsJsonConverter(),
            new IconJsonConverter(),
            new InputBorderJsonConverter(),
        }
    };

    [Test]
    public void IconDataTest()
    {
        var icon = MaterialIcons.Search;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(icon, SerializerOptions);
        var res = JsonSerializer.Deserialize<IconData>(bytes, SerializerOptions);
        Assert.True(icon.CodePoint == res.CodePoint);
        Assert.True(icon.Asset.AssemblyName == res.Asset.AssemblyName);
    }

    [Test]
    public void EdgeInsetsTest()
    {
        var edge1 = EdgeInsets.All(10);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(edge1, SerializerOptions);
        var edge2 = JsonSerializer.Deserialize<EdgeInsets>(bytes, SerializerOptions);
        Assert.True(edge1 == edge2);

        var edge3 = EdgeInsets.Only(1, 2, 3, 4);
        bytes = JsonSerializer.SerializeToUtf8Bytes(edge3, SerializerOptions);
        var edge4 = JsonSerializer.Deserialize<EdgeInsets>(bytes, SerializerOptions);
        Assert.True(edge3 == edge4);
    }

    [Test]
    public void InputBorderTest()
    {
        var b1 = new OutlineInputBorder(new BorderSide(Colors.Red, 2f), BorderRadius.Circular(4f));
        var json = JsonSerializer.Serialize(b1, typeof(InputBorder), SerializerOptions);
        var b2 = (OutlineInputBorder)JsonSerializer.Deserialize<InputBorder>(json, SerializerOptions)!;
        Assert.True(b2.BorderRadius == b1.BorderRadius);
        Assert.True(b2.BorderSide == b1.BorderSide);

        var b3 = new UnderlineInputBorder(new BorderSide(Colors.Red, 2f));
        json = JsonSerializer.Serialize(b3, typeof(InputBorder), SerializerOptions);
        var b4 = (UnderlineInputBorder)JsonSerializer.Deserialize<InputBorder>(json, SerializerOptions)!;
        Assert.True(b4.BorderSide == b3.BorderSide);
    }

    [Test]
    public void OtherTest()
    {
        object? obj = null;
        var json = JsonSerializer.Serialize(obj, typeof(int?));
    }
}