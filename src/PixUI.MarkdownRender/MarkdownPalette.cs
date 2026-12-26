namespace PixUI.MarkdownRender;

/// <summary>
/// 共享 Markdown 渲染调色板：AIChatBox（聊天流式展示）与 MarkdownEditor（所见即所得编辑）绘制色的单一事实源。
/// 默认值即原浅色主题配色；宿主可在启动时整体覆写各静态属性以适配暗色主题（文本/字号类仍跟随 Theme.TextColor / Theme.FontSize）。
/// 注意：代码块语法高亮色由 TextMateSharp 主题决定，不在本调色板范围内。
/// </summary>
public static class MarkdownPalette
{
    // ==== 主题 ====

    /// <summary>是否暗色主题（宿主写入；各 token 的暗色变体后续接入，本期预留）</summary>
    public static bool IsDark { get; set; } = false;

    // ==== 选区与光标 ====

    /// <summary>段落/代码选区高亮背景（半透明蓝）</summary>
    public static Color SelectionBackground { get; set; } = new(167, 209, 255, 50);

    /// <summary>文本光标颜色</summary>
    public static Color Caret { get; set; } = Colors.Black;

    // ==== 行内文本 ====

    /// <summary>链接文字颜色</summary>
    public static Color InlineLinkColor { get; set; } = Colors.Blue;

    /// <summary>行内代码文字颜色</summary>
    public static Color InlineCodeColor { get; set; } = Colors.DarkGray;

    // ==== 表格 ====

    /// <summary>表格网格线与外框颜色</summary>
    public static Color TableBorder { get; set; } = new(0xFFB8B8B8);

    /// <summary>表头行背景色</summary>
    public static Color TableHeaderBackground { get; set; } = new(0xFFF1F1F1);

    // ==== 列表 ====

    /// <summary>列表圆点标记与未勾选任务框的颜色</summary>
    public static Color ListMarker { get; set; } = new(0xFF777777);

    /// <summary>已勾选任务框对勾颜色</summary>
    public static Color CheckboxCheckMark { get; set; } = new(0xFF333333);

    // ==== 引用块 ====

    /// <summary>引用块左侧竖条颜色</summary>
    public static Color QuoteBar { get; set; } = new(0xFFAAAAAA);

    /// <summary>引用块底色（拍板：保留底色并自定义为冷灰；置 null 可关闭底色）</summary>
    public static Color? QuoteBackground { get; set; } = new Color(0xFFF5F7FA);

    // ==== 分隔线 ====

    /// <summary>分隔线（thematic break）水平线颜色</summary>
    public static Color HorizontalRule { get; set; } = Colors.LightGray;

    // ==== 未支持块占位 ====

    /// <summary>未支持块占位的背景色（半透明琥珀色警示）</summary>
    public static Color UnsupportedBlockBackground { get; set; } = new(255, 193, 7, 64);

    // ==== 代码块（外壳） ====

    /// <summary>代码块整体背景（含头部）</summary>
    public static Color CodeBackground { get; set; } = new(0xFFF3F4F6);

    /// <summary>代码块外框与头部分隔线</summary>
    public static Color CodeBorder { get; set; } = new(0xFFD8DDE3);

    /// <summary>代码块 Copy/Preview 按钮底色</summary>
    public static Color CodeButtonBackground { get; set; } = new(0xFFE2E6EA);

    // ==== 代码编辑区（CodeEditSession） ====

    /// <summary>代码编辑区文本背景</summary>
    public static Color CodeAreaBackground { get; set; } = new(0xFFFFFFFF);

    /// <summary>行号槽背景</summary>
    public static Color CodeGutterBackground { get; set; } = new(0xFFF3F3F3);

    /// <summary>行号文字颜色</summary>
    public static Color CodeLineNumber { get; set; } = new(0xFF606366);

    /// <summary>无高亮 token 时的代码正文默认色</summary>
    public static Color CodeText { get; set; } = new(0xFF000000);

    // ==== 工具栏 ====

    /// <summary>工具栏背景</summary>
    public static Color ToolbarBackground { get; set; } = new(0xFFF4F4F4);

    /// <summary>工具栏底边线与分隔符</summary>
    public static Color ToolbarDivider { get; set; } = new(0xFFD0D0D0);

    /// <summary>工具栏按钮悬停/按下背景</summary>
    public static Color ToolbarHover { get; set; } = new(0xFFE1E1E1);

    // ==== 标题下拉菜单 ====

    /// <summary>菜单背景</summary>
    public static Color MenuBackground { get; set; } = new(0xFFFFFFFF);

    /// <summary>菜单边框</summary>
    public static Color MenuBorder { get; set; } = new(0xFFD0D0D0);

    /// <summary>菜单项悬停背景</summary>
    public static Color MenuHover { get; set; } = new(0xFFEFEFEF);

    /// <summary>菜单当前级别项背景</summary>
    public static Color MenuCurrent { get; set; } = new(0xFFE1E1E1);

    /// <summary>菜单不可转换时文字颜色</summary>
    public static Color MenuDisabled { get; set; } = new(0xFFAAAAAA);
}