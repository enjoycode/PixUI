namespace PixUI;

/// <summary>
/// 允许指定大小的组件
/// </summary>
public interface ISizable
{
    BindableProperty<float?> Width { get; set; }
    BindableProperty<float?> Height { get; set; }
}