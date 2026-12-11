using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace PixUI.Demo.Agent.Tools;

public static class CodeTool
{
    private static readonly PlaygroundContext Ctx = PlaygroundContext.Instance;

    [Description(
        "Read demo code with line numbers before editing. " +
        "Returns lines formatted as 'L{lineNumber}: {lineText}' with 1-based line numbers; " +
        "use these line numbers to build the git diff passed to WriteDemoCode. " +
        "offset is the 1-based line number to start from; limit is the maximum number of lines to return (-1 = to the end).")]
    public static async Task<string> ReadDemoCode(
        [Description("1-based line number where reading starts (1 = first line).")]
        int offset,
        [Description("Maximum number of lines to return; use -1 to read through the end of the file.")]
        int limit)
    {
        if (offset < 1) throw new ArgumentOutOfRangeException(nameof(offset));

        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        var lines = text.Lines;

        var end = limit < 0 ? lines.Count : Math.Min(lines.Count, offset - 1 + limit);
        var sb = new StringBuilder();
        using var tw = new StringWriter(sb);
        for (var i = offset - 1; i < end; i++)
        {
            sb.Append('L').Append(i + 1).Append(": ");
            text.Write(tw, lines[i].SpanIncludingLineBreak);
        }

        return sb.ToString();
    }

    [Description(
        "Edit the demo code by applying a standard git diff (unified diff format). " +
        "Call ReadDemoCode first and base the diff on the returned content and line numbers. " +
        "Each hunk starts with '@@ -oldStart,oldLines +newStart,newLines @@' using the same 1-based line " +
        "numbers as ReadDemoCode; lines starting with ' ' are context, '-' lines are removed, " +
        "'+' lines are added. Context and removed lines must match the current file exactly, " +
        "otherwise the edit is rejected.")]
    public static async Task WriteDemoCode(
        [Description(
            "The unified diff (git diff format) to apply to the demo code; may contain multiple hunks.")]
        string diff)
    {
        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        var changes = GetTextChanges(text, diff);
        // Apply bottom-up so earlier changes do not shift the spans of later ones.
        for (var i = changes.Count - 1; i >= 0; i--)
        {
            var change = changes[i];
            Ctx.CodeEditorController.Replace(change.Span.Start, change.Span.Length, change.NewText ?? string.Empty);
        }
    }

    [Description("Get demo code problems")]
    public static async Task<CodeProblem[]> GetDemoCodeProblems(bool errorOnly)
    {
        var problems = await Ctx.GetProblems();
        if (errorOnly)
            problems = problems.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        return problems.Select(d =>
            {
                var textSpan = d.Location.GetMappedLineSpan();
                return new CodeProblem()
                {
                    IsError = d.Severity == DiagnosticSeverity.Error,
                    Message = d.GetMessage(),
                    StartLine = textSpan.StartLinePosition.Line + 1,
                    StartColumn = textSpan.StartLinePosition.Character + 1,
                    EndLine = textSpan.EndLinePosition.Line + 1,
                    EndColumn = textSpan.EndLinePosition.Character + 1,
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

    #region ====Diff Helpers====

    private static readonly Regex HunkHeaderRegex = new(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@",
        RegexOptions.Compiled);

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\r' or '\n')
            {
                lines.Add(text.Substring(start, i - start));
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                start = i + 1;
            }
        }

        if (start < text.Length)
            lines.Add(text[start..]);
        return lines;
    }

    private static List<TextChange> GetTextChanges(SourceText sourceText, string diff)
    {
        var hunks = ParseDiffHunks(diff);
        if (hunks.Count == 0)
            throw new ArgumentException(
                "The diff contains no hunk; expected at least one hunk header starting with @@.");

        var lines = sourceText.Lines;
        var eol = GetNewLine(sourceText);
        var changes = new List<TextChange>();
        // Exclusive end offset of the previous hunk; hunks must be ordered and non-overlapping
        // because the changes are applied bottom-up against the original text.
        var previousEnd = 0;

        foreach (var hunk in hunks)
        {
            if (hunk.OldLines.Count > 0)
            {
                // Diff line numbers are 1-based; SourceText.Lines is 0-based.
                var firstLine = hunk.OldStart - 1;
                var lastLine = firstLine + hunk.OldLines.Count - 1;
                if (firstLine < 0 || lastLine >= lines.Count)
                    throw new ArgumentException(
                        $"Hunk {hunk.Index} (@@ -{hunk.OldStart} @@) is out of range for the current file of {lines.Count} line(s).");

                for (var i = 0; i < hunk.OldLines.Count; i++)
                {
                    var expected = hunk.OldLines[i];
                    var actual = sourceText.ToString(lines[firstLine + i].Span);
                    if (actual != expected)
                        throw new ArgumentException(
                            $"Hunk {hunk.Index} does not match the current code at line {firstLine + i + 1}: " +
                            $"expected [{expected}], found [{actual}]. " +
                            "Call ReadDemoCode again to refresh the content and line numbers.");
                }

                var span = TextSpan.FromBounds(lines[firstLine].Span.Start, lines[lastLine].SpanIncludingLineBreak.End);
                if (span.Start < previousEnd)
                    throw new ArgumentException(
                        $"Hunk {hunk.Index} overlaps the previous hunk or is out of order; hunks must be ordered and non-overlapping.");

                var newText = string.Join(eol, hunk.NewLines);
                if (newText.Length > 0 && lines[lastLine].SpanIncludingLineBreak.Length > lines[lastLine].Span.Length)
                    newText += eol; // the replaced range includes the trailing line break
                changes.Add(new TextChange(span, newText));
                previousEnd = span.End;
            }
            else
            {
                // Pure insertion hunk (OldLines empty): OldStart is the 1-based line after which the new lines go.
                var insertAtEnd = hunk.OldStart >= lines.Count;
                var offset = insertAtEnd ? sourceText.Length : lines[hunk.OldStart].Span.Start;
                if (offset < previousEnd)
                    throw new ArgumentException(
                        $"Hunk {hunk.Index} overlaps the previous hunk or is out of order; hunks must be ordered and non-overlapping.");

                var newText = string.Join(eol, hunk.NewLines);
                if (newText.Length > 0)
                    newText = insertAtEnd && !EndsWithLineBreak(sourceText) ? eol + newText : newText + eol;
                changes.Add(new TextChange(new TextSpan(offset, 0), newText));
                previousEnd = offset;
            }
        }

        return changes;
    }

    private static bool EndsWithLineBreak(SourceText text)
    {
        if (text.Length == 0)
            return true;
        var lastLine = text.Lines[text.Lines.Count - 1];
        return lastLine.SpanIncludingLineBreak.Length > lastLine.Span.Length;
    }

    private static string GetNewLine(SourceText text)
    {
        foreach (var line in text.Lines)
        {
            var lineBreak = line.SpanIncludingLineBreak;
            if (lineBreak.Length > line.Span.Length)
                return text.ToString(TextSpan.FromBounds(line.Span.End, lineBreak.End));
        }

        return "\n";
    }

    private static List<DiffHunk> ParseDiffHunks(string diff)
    {
        var hunks = new List<DiffHunk>();
        DiffHunk? current = null;
        var expectedOldCount = 0;
        var expectedNewCount = 0;

        foreach (var line in SplitLines(diff))
        {
            if (line.StartsWith("@@"))
            {
                if (current != null)
                    ValidateHunkCounts(current, expectedOldCount, expectedNewCount);
                var match = HunkHeaderRegex.Match(line);
                if (!match.Success)
                    throw new ArgumentException(
                        $"Malformed hunk header: [{line}]. Expected format: @@ -oldStart,oldLines +newStart,newLines @@");
                current = new DiffHunk
                {
                    Index = hunks.Count + 1,
                    OldStart = int.Parse(match.Groups[1].Value)
                };
                expectedOldCount = match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : 1;
                expectedNewCount = match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : 1;
                hunks.Add(current);
            }
            else if (current != null)
            {
                if (line.Length > 0 && line[0] == '\\')
                    continue; // skip git's no-newline marker line
                if (line.Length == 0 || line[0] == ' ')
                {
                    var context = line.Length > 0 ? line[1..] : string.Empty;
                    current.OldLines.Add(context);
                    current.NewLines.Add(context);
                }
                else if (line[0] == '-')
                {
                    current.OldLines.Add(line[1..]);
                }
                else if (line[0] == '+')
                {
                    current.NewLines.Add(line[1..]);
                }
                else
                {
                    throw new ArgumentException(
                        $"Unexpected diff line: [{line}]. Expected a hunk body line starting with ' ', '-' or '+'.");
                }
            }
            // Lines before the first hunk (diff --git / --- / +++ / index ...) are ignored.
        }

        if (current != null)
            ValidateHunkCounts(current, expectedOldCount, expectedNewCount);
        return hunks;
    }

    private static void ValidateHunkCounts(DiffHunk hunk, int expectedOldCount, int expectedNewCount)
    {
        if (hunk.OldLines.Count != expectedOldCount || hunk.NewLines.Count != expectedNewCount)
            throw new ArgumentException(
                $"Hunk {hunk.Index} count mismatch: the header declares {expectedOldCount} old line(s) and " +
                $"{expectedNewCount} new line(s), but the body has {hunk.OldLines.Count} old line(s) and " +
                $"{hunk.NewLines.Count} new line(s).");
    }

    private sealed class DiffHunk
    {
        public int Index { get; init; }
        public int OldStart { get; init; }
        public List<string> OldLines { get; } = [];
        public List<string> NewLines { get; } = [];
    }

    #endregion
}