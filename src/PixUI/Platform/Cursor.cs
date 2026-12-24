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

    public Cursor IBeam { get; }

    public Cursor ResizeLR { get; }

    public Cursor ResizeUD { get; }

    public void SetCursor(Cursor cursor);
}
