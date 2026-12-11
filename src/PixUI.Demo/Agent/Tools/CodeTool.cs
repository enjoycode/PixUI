using System;
using System.Collections.Generic;
using System.ComponentModel;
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
        for (var i = offset - 1; i < end; i++)
        {
            var lineSpanWithLineBreak = lines[i].SpanIncludingLineBreak;
            sb.Append('L').Append(i + 1).Append(": ")
                .Append(lineSpanWithLineBreak);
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
        var newCode = ApplyDiff(text.ToString(), diff);
        Ctx.CodeEditorController.Replace(newCode);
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
                    StartColumn = textSpan.StartLinePosition.Character,
                    EndLine = textSpan.EndLinePosition.Line + 1,
                    EndColumn = textSpan.EndLinePosition.Character,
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

    private static string ApplyDiff(string content, string diff)
    {
        var lines = SplitLines(content);
        var hunks = ParseDiffHunks(diff);
        if (hunks.Count == 0)
            throw new ArgumentException("The diff contains no hunk; expected at least one '@@ ... @@' header.");

        // Apply hunks bottom-up so earlier edits do not shift the line numbers of later hunks.
        foreach (var hunk in hunks.OrderByDescending(h => h.OldStart))
        {
            var startIndex = hunk.OldLines.Count > 0
                ? hunk.OldStart - 1
                : Math.Clamp(hunk.OldStart, 0, lines.Count);
            if (startIndex < 0 || startIndex + hunk.OldLines.Count > lines.Count)
                throw new ArgumentException(
                    $"Hunk {hunk.Index} (@@ -{hunk.OldStart} @@) is out of range for the current file of {lines.Count} line(s).");

            for (var i = 0; i < hunk.OldLines.Count; i++)
            {
                var expected = hunk.OldLines[i];
                var actual = lines[startIndex + i];
                if (actual != expected)
                    throw new ArgumentException(
                        $"Hunk {hunk.Index} does not match the current code at line {startIndex + i + 1}: " +
                        $"expected [{expected}], found [{actual}]. " +
                        "Call ReadDemoCode again to refresh the content and line numbers.");
            }

            lines.RemoveRange(startIndex, hunk.OldLines.Count);
            lines.InsertRange(startIndex, hunk.NewLines);
        }

        var eol = content.Contains("\r\n") ? "\r\n" : "\n";
        var endsWithBreak = content.Length > 0 && content[^1] is '\n' or '\r';
        var result = string.Join(eol, lines);
        if (endsWithBreak && lines.Count > 0)
            result += eol;
        return result;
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