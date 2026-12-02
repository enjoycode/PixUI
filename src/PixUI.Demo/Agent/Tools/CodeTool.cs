using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace PixUI.Demo.Agent.Tools;

public static class CodeTool
{
    private static readonly PlaygroundContext Ctx = PlaygroundContext.Instance;

    [Description("Read demo code")]
    public static async Task<string> ReadDemoCode()
    {
        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        return text.ToString();
    }

    [Description("Replace demo code. The replacement must preserve every original class name.")]
    public static async Task ReplaceDemoCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new FormatException("示例代码不能为空");

        var originalText = await Ctx.RoslynDocument.GetTextAsync();
        ValidateClassNames(originalText.ToString(), code);
        Ctx.CodeEditorController.Replace(code);
    }

    [Description("Patch demo code with a unified diff. The result must preserve every original class name.")]
    public static async Task PatchDemoCode([Description("unified diff (git diff)")] string diffCode)
    {
        if (string.IsNullOrWhiteSpace(diffCode))
            throw new FormatException("Git diff 不能为空");

        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        var changes = ApplyUnifiedDiff(text, diffCode);
        var proposedText = text.WithChanges(changes);
        ValidateClassNames(text.ToString(), proposedText.ToString());
        for (var i = changes.Count - 1; i >= 0; i--)
        {
            var change = changes[i];
            Ctx.CodeEditorController.Replace(
                change.Span.Start, change.Span.Length, change.NewText ?? string.Empty);
        }
    }

    private static void ValidateClassNames(string originalCode, string proposedCode)
    {
        var originalNames = GetClassNames(originalCode);
        var proposedNames = GetClassNames(proposedCode);
        var unchanged = originalNames.SequenceEqual(proposedNames);
        if (unchanged)
            return;

        var removedOrRenamed = originalNames.Except(proposedNames).ToArray();
        var added = proposedNames.Except(originalNames).ToArray();
        var details = new List<string>();
        if (removedOrRenamed.Length > 0)
            details.Add($"缺失或重命名: {string.Join(", ", removedOrRenamed)}");
        if (added.Length > 0)
            details.Add($"新增类名: {string.Join(", ", added)}");

        throw new InvalidOperationException(
            $"修改被拒绝：示例代码必须保留原有class name。{string.Join("；", details)}");
    }

    private static string[] GetClassNames(string code)
    {
        var syntaxRoot = CSharpSyntaxTree.ParseText(code).GetRoot();
        return syntaxRoot.DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Select(declaration => declaration.Identifier.ValueText)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    private static List<TextChange> ApplyUnifiedDiff(SourceText originalText, string diffCode)
    {
        var diffLines = diffCode.Replace("\r\n", "\n").Split('\n');
        var changes = new List<TextChange>();
        var originalPosition = 0;
        var newPosition = 0;
        var foundHunk = false;
        var lineCount = originalText.Length == 0 ? 0 : originalText.Lines.Count;
        if (lineCount > 0 && originalText.Lines[lineCount - 1].Span.Length == 0 &&
            originalText.Lines[lineCount - 1].Start == originalText.Length &&
            GetLineBreakLength(originalText.Lines[lineCount - 2]) > 0)
            lineCount--;

        for (var i = 0; i < diffLines.Length; i++)
        {
            var header = Regex.Match(diffLines[i],
                "^@@ -(\\d+)(?:,(\\d+))? \\+(\\d+)(?:,(\\d+))? @@");
            if (!header.Success)
                continue;

            foundHunk = true;
            var oldStart = int.Parse(header.Groups[1].Value);
            var oldCount = header.Groups[2].Success ? int.Parse(header.Groups[2].Value) : 1;
            var newStart = int.Parse(header.Groups[3].Value);
            var newCount = header.Groups[4].Success ? int.Parse(header.Groups[4].Value) : 1;
            if (oldCount == 0 && newCount == 0)
                throw new FormatException("Git diff 中的 hunk 不能同时为空");

            var oldHunkPosition = oldCount == 0 ? oldStart : oldStart - 1;
            var newHunkPosition = newCount == 0 ? newStart : newStart - 1;

            if (oldHunkPosition < originalPosition || oldHunkPosition > lineCount)
                throw new FormatException("Git diff 中的 hunk 行范围无效");

            var unchangedLines = oldHunkPosition - originalPosition;
            if (newHunkPosition != newPosition + unchangedLines)
                throw new FormatException("Git diff 中的 hunk 行范围不连续");
            newPosition += unchangedLines;

            var spanStart = GetLineStart(originalText, oldHunkPosition, lineCount);
            var outputLines = new List<string>();

            var consumedOldLines = 0;
            var producedNewLines = 0;
            while (consumedOldLines < oldCount || producedNewLines < newCount)
            {
                if (++i >= diffLines.Length)
                    throw new FormatException("Git diff 的 hunk 内容不完整");

                var line = diffLines[i];
                if (line.StartsWith("\\ No newline at end of file", StringComparison.Ordinal))
                    continue;
                if (line.Length == 0)
                    throw new FormatException("Git diff 的 hunk 行缺少前缀");

                switch (line[0])
                {
                    case ' ':
                    case '-':
                        if (consumedOldLines >= oldCount || originalPosition >= lineCount ||
                            originalText.Lines[originalPosition].ToString() != line[1..])
                            throw new FormatException("Git diff 与当前示例代码不匹配");

                        if (line[0] == ' ')
                        {
                            outputLines.Add(line[1..]);
                            producedNewLines++;
                        }

                        originalPosition++;
                        consumedOldLines++;
                        break;
                    case '+':
                        if (producedNewLines >= newCount)
                            throw new FormatException("Git diff 的 hunk 行数与标记不匹配");
                        outputLines.Add(line[1..]);
                        producedNewLines++;
                        break;
                    default:
                        throw new FormatException("Git diff 包含无效的 hunk 行");
                }
            }

            if (consumedOldLines != oldCount || producedNewLines != newCount)
                throw new FormatException("Git diff 的 hunk 行数与标记不匹配");

            var spanEnd = GetLineStart(originalText, originalPosition, lineCount);
            var span = TextSpan.FromBounds(spanStart, spanEnd);
            var replacement = BuildHunkReplacement(
                originalText, span, oldHunkPosition, oldCount, outputLines, lineCount);
            if (span.Length != 0 || replacement.Length != 0)
                changes.Add(new TextChange(span, replacement));
            newPosition += producedNewLines;
        }

        if (!foundHunk)
            throw new FormatException("Git diff 中未找到有效的 hunk");

        for (var i = 1; i < changes.Count; i++)
        {
            if (changes[i].Span.Start < changes[i - 1].Span.End ||
                (changes[i].Span.Length == 0 && changes[i - 1].Span.Length == 0 &&
                 changes[i].Span.Start == changes[i - 1].Span.Start))
                throw new FormatException("Git diff 中的 hunk 范围重叠");
        }

        return changes;
    }

    private static int GetLineStart(SourceText text, int lineIndex, int lineCount) =>
        lineIndex == lineCount ? text.Length : text.Lines[lineIndex].Start;

    private static string BuildHunkReplacement(
        SourceText text,
        TextSpan span,
        int oldStart,
        int oldCount,
        IReadOnlyList<string> outputLines,
        int lineCount)
    {
        if (outputLines.Count == 0)
            return string.Empty;

        var lineBreak = GetLineBreak(text, oldStart, oldCount, lineCount);
        var replacement = string.Join(lineBreak, outputLines);
        if (oldCount > 0)
        {
            var lastLine = text.Lines[oldStart + oldCount - 1];
            var lineBreakLength = GetLineBreakLength(lastLine);
            if (lineBreakLength > 0)
                replacement += text.ToString(new TextSpan(lastLine.End, lineBreakLength));
            return replacement;
        }

        if (span.Start == text.Length)
        {
            if (text.Length == 0)
                return replacement;

            var lastLine = text.Lines[lineCount - 1];
            var lineBreakLength = GetLineBreakLength(lastLine);
            return lineBreakLength > 0
                ? replacement + text.ToString(new TextSpan(lastLine.End, lineBreakLength))
                : lineBreak + replacement;
        }

        return replacement + lineBreak;
    }

    private static string GetLineBreak(SourceText text, int oldStart, int oldCount, int lineCount)
    {
        if (oldCount > 0)
        {
            var line = text.Lines[oldStart];
            var lineBreakLength = GetLineBreakLength(line);
            if (lineBreakLength > 0)
                return text.ToString(new TextSpan(line.End, lineBreakLength));
        }

        if (oldStart < lineCount)
        {
            var line = text.Lines[oldStart];
            var lineBreakLength = GetLineBreakLength(line);
            if (lineBreakLength > 0)
                return text.ToString(new TextSpan(line.End, lineBreakLength));
        }

        if (oldStart > 0)
        {
            var line = text.Lines[oldStart - 1];
            var lineBreakLength = GetLineBreakLength(line);
            if (lineBreakLength > 0)
                return text.ToString(new TextSpan(line.End, lineBreakLength));
        }

        return "\n";
    }

    private static int GetLineBreakLength(TextLine line) =>
        line.SpanIncludingLineBreak.Length - line.Span.Length;

    [Description("Get demo code problems")]
    public static async Task<CodeProblem[]> GetDemoCodeProblems(bool errorOnly)
    {
        var problems = await Ctx.GetProblems();
        if (errorOnly)
            problems = problems.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        return problems.Select(d =>
            {
                var span = d.Location.GetMappedLineSpan();
                return new CodeProblem()
                {
                    IsError = d.Severity == DiagnosticSeverity.Error,
                    Message = d.GetMessage(),
                    StartLine = span.StartLinePosition.Line,
                    StartColumn = span.StartLinePosition.Character,
                    EndLine = span.EndLinePosition.Line,
                    EndColumn = span.EndLinePosition.Character
                };
            })
            .ToArray();
    }


    public sealed class CodeProblem
    {
        public bool IsError { get; set; }
        public string Message { get; set; } = string.Empty;
        public int StartLine { get; set; }
        public int StartColumn { get; set; }
        public int EndLine { get; set; }
        public int EndColumn { get; set; }
    }
}