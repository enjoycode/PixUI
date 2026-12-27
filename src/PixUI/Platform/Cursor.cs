namespace PixUI;

/// <summary>
/// 平台光标对象：由各应用的 IPlatformCursors 创建、须配套该应用的 SetCursor 使用。
/// </summary>
public abstract class Cursor
{
}

public interface IPlatformCursors
{
    public Cursor Arrow { get; }

    public Cursor Hand { get; }

    /// <summary>
    /// 移动语义光标；平台没有精确实现时默认回退为 Arrow。
    /// </summary>
    public Cursor Move => Arrow;

    public Cursor IBeam { get; }

    public Cursor ResizeLR { get; }

    public Cursor ResizeUD { get; }

    /// <summary>
    /// 右下角缩放手柄光标。平台没有精确实现时，默认回退为水平缩放光标。
    /// </summary>
    public Cursor ResizeBottomRight => ResizeLR;

    public void SetCursor(Cursor cursor);
}