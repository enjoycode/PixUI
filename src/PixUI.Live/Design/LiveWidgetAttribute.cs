using System;

namespace PixUI;

[AttributeUsage(AttributeTargets.Class)]
public sealed class LiveWidgetAttribute : Attribute
{
    public LiveWidgetAttribute(string catalog = "", string name = "", string icon = "")
    {
        Catalog = catalog;
        Name = name;
        Icon = icon;
    }

    public readonly string Catalog;
    public readonly string Name;
    public readonly string Icon;
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class LivePropertyAttribute : Attribute
{
    public LivePropertyAttribute(bool isCtorParameter = false, object? initValue = null, string? editor = null)
    {
        Editor = editor;
        InitValue = initValue;
        IsCtorParameter = isCtorParameter;
    }

    /// <summary>
    /// 指定属性编辑器名称
    /// </summary>
    public readonly string? Editor;

    /// <summary>
    /// 属性的初始化值
    /// </summary>
    public readonly object? InitValue;

    /// <summary>
    /// 是否作为构造参数
    /// </summary>
    public readonly bool IsCtorParameter; //TODO:待移除
}