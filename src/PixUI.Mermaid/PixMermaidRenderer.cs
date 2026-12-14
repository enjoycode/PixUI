using Mermaider;
using Mermaider.Layout;
using Mermaider.Models;
using Mermaider.Parsing;

namespace PixUI.Mermaid;

public static class PixMermaidRenderer
{
    public static IPicture RenderPicture(string text)
    {
        var (cleaned, metadata) = DiagramPreprocessor.Process(text);
        var lines = MermaidRenderer.PreprocessLines(cleaned);
        if (lines.Length == 0)
            throw new MermaidParseException("Empty mermaid diagram");

        var diagramType = DiagramDetector.Detect(cleaned.AsSpan());
        switch (diagramType)
        {
            case DiagramType.Flowchart:
            {
                var parsed = FlowchartParser.Parse(lines);
                var positioned = LightweightLayoutEngine.Layout(parsed);
                return PixRenderer.Render(positioned, diagramType);
            }
            case DiagramType.State:
            {
                var parsed = StateParser.Parse(lines);
                var positioned = LightweightLayoutEngine.Layout(parsed);
                return PixRenderer.Render(positioned, diagramType);
            }
            case DiagramType.Sequence:
            {
                var parsed = SequenceParser.Parse(lines);
                var positioned = SequenceLayout.Layout(parsed);
                return PixSequenceRenderer.Render(positioned);
            }
            case DiagramType.Class:
            {
                var parsed = ClassParser.Parse(lines);
                var positioned = LightweightClassLayoutEngine.Layout(parsed);
                return PixClassRenderer.Render(positioned);
            }
            case DiagramType.Mindmap:
            {
                var mindmapLines = MermaidRenderer.PreprocessLinesPreserveIndent(cleaned);
                var diagram = MindmapParser.Parse(mindmapLines);
                return PixMindmapRenderer.Render(diagram);
            }
            case DiagramType.TreeView:
            {
                var treeLines = MermaidRenderer.PreprocessLinesPreserveIndent(cleaned);
                var (_, filteredLines) = AccessibilityParser.Extract(treeLines);
                var diagram = TreeViewParser.Parse(filteredLines);
                return PixTreeViewRenderer.Render(diagram);
            }
            case DiagramType.Pie:
            {
                var chart = PieParser.Parse(lines);
                return PixPieRenderer.Render(chart);
            }
            case DiagramType.XyChart:
            {
                var chart = XyChartParser.Parse(lines);
                return PixXyChartRenderer.Render(chart);
            }
            default:
                throw new NotImplementedException($"{diagramType}");
        }
    }
}