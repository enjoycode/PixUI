using System.Runtime.CompilerServices;

namespace PixUI;

public static class Theme
{
    public static bool IsDark { get; private set; } = false;

    public static DefaultStyle<Color> TextColor { get; private set; } = Colors.Black;

    public static DefaultStyle<Color> IconColor { get; private set; } = new Color(0xFF5F6368);

    public static DefaultStyle<float> FontSize { get; private set; } = 14;

    public static DefaultStyle<Color> FocusedColor { get; private set; } = new Color(0xFF2196F3);

    public static DefaultStyle<float> FocusedBorderWidth { get; private set; } = 2.0f;

    public static DefaultStyle<Color> CaretColor { get; private set; } = new Color(0xFF2196F3);

    public static DefaultStyle<Color> AccentColor { get; private set; } = new Color(0xFFF7821B);

    public static DefaultStyle<Color> BackgroundColor { get; private set; } = Colors.White;

    public static DefaultStyle<Color> ShadowColor { get; private set; } = Colors.Black;

    public static DefaultStyle<Color> InfoColor { get; private set; } = new Color(0xFF0288D1);
    public static DefaultStyle<Color> WarnColor { get; set; } = new Color(0xFFED6C02);
    public static DefaultStyle<Color> ErrorColor { get; set; } = new Color(0xFFD32F2F);
    public static DefaultStyle<Color> SuccessColor { get; set; } = new Color(0xFF2E7D32);


    /// <summary>
    /// 禁用的组件的背景色
    /// </summary>
    public static DefaultStyle<Color> DisabledBgColor { get; private set; } = new Color(0xFFF5F7FA);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T GetDefaultStyle<T>() where T : Style, IStyle<T>, new()
    {
        T.Default ??= new T() { Owner = null };
        return T.Default;
    }

    public static void ApplyTheme(ITheme theme)
    {
        theme.OnApply();
        //TODO: relayout all
    }
}

public interface ITheme
{
    void OnApply();
}

// public class LightTheme : ITheme
// {
//     public void ApplyTheme()
//     {
//         Theme.FontSize = 13f;
//         ButtonStyle.Default = new ButtonStyle()
//         {
//             IsDefault = true,
//             FontSize = 15f,
//         };
//     }
// }