
用PixUI框架实现Markdown所见即所得编辑器

## 要求

* 使用Markdig解析文档为Dom树;
* 根据Dom树按Block级别转换为对应的元素布局并渲染；
* 根据光标位置及输入修改相应的Dom并尽量局部重布局及渲染；
* 自定义HitTest及HitTestResult, 包括命中块及内部的元素（如命中代码块的复制按钮);
* 鼠标拖动选择时高亮选择区域，支持复制粘贴（内容为原markdown文本）;
* 渲染部分可参考 `PixUI.AIChatBox` 下的 `MarkdownElement` 及 `Markdown`目录内对应的元素


## Markdown块级组件

使用块级元素封装 Markdig 原始的Node, 自定义绘制，自定义HitTest, **不要用Widget来实现** 太重量不利于大文档。

- [x] MarkdownParagraphElement
- [x] MarkdownTableBlockElement（单元格中的段落复用 MarkdownParagraphElement）

## 当前原型

`MarkdownEditor` 组件用于验证块级 Markdown 的所见即所得编辑：普通段落及表格单元格中的段落均支持点击定位、拖动选择、文本输入/删除、加粗/斜体/删除线；在段尾按回车会在相同容器中新建段落。`Ctrl+Home`/`Ctrl+End`（macOS 为 `Meta+Home`/`Meta+End`）可跳转到当前单元格段落内容的开头/结尾。独立的 `MarkdownSelectionManager` 管理当前段落、焦点和 Overlay 光标/选区。可通过 `showToolbar: true` 显示顶部工具栏，插入表格、代码块、任务列表或段落。块级元素不继承 Widget；`MarkdownEditor` 作为输入与绘制宿主。

目前块工厂支持段落、表格、围栏代码块和列表/任务列表；表格单元格中的段落复用 `MarkdownParagraphElement`，表格、代码块及列表提供基础布局与绘制。代码块和列表内容尚不支持直接编辑。后续可通过扩展 `MarkdownBlockElement` 和块元素工厂支持更多块。

```csharp
using PixUI.Markdown;

var editor = new MarkdownEditor("编辑 **格式化段落**，然后在末尾按回车。", showToolbar: true);
```