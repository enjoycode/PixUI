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

    [Description(
        "Read demo code before editing so you can determine the exact range for WriteDemoCode. " +
        "offset is zero-based and length is a count of C# string characters (UTF-16 code units); " +
        "use length=-1 to read from offset through the end.")]
    public static async Task<string> ReadDemoCode(
        [Description("Zero-based character offset where reading starts.")]
        int offset,
        [Description("Number of characters to read; use -1 to read from offset through the end.")]
        int length)
    {
        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        length = length < 0 ? text.Length : Math.Min(text.Length - offset, length);
        return text.ToString(new TextSpan(offset, length));
    }

    [Description(
        "Edit the demo code by replacing a character range. Call ReadDemoCode first to locate the exact existing text. " +
        "To replace existing code, pass its zero-based start offset and the number of existing characters to replace; " +
        "do not use length=0 unless inserting. To replace the entire file, use offset=0 and length=-1;" +
        "To insert, use length=0 and the insertion offset. Offsets and lengths are measured in " +
        "C# string characters (UTF-16 code units).")]
    public static async Task WriteDemoCode(
        [Description(
            "Zero-based character offset in the current demo code where the edit starts. Read the code first to determine it.")]
        int offset,
        [Description(
            "Number of existing characters to replace starting at offset. Use 0 only to insert without replacing existing code.")]
        int length,
        [Description(
            "Code to insert in place of the selected range. Use an empty string only when deleting an existing range (length > 0).")]
        string newCode)
    {
        if (newCode.Length == 0 && length == 0)
            throw new ArgumentException("length and newCode are empty");

        var doc = Ctx.RoslynDocument;
        var text = await doc.GetTextAsync();
        length = length == -1 ? text.Length - offset : Math.Min(text.Length - offset, length);
        Ctx.CodeEditorController.Replace(offset, length, newCode);
    }

    [Description("Get demo code problems")]
    public static async Task<CodeProblem[]> GetDemoCodeProblems(bool errorOnly)
    {
        var problems = await Ctx.GetProblems();
        if (errorOnly)
            problems = problems.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        return problems.Select(d => new CodeProblem()
            {
                IsError = d.Severity == DiagnosticSeverity.Error,
                Message = d.GetMessage(),
                Offset = d.Location.SourceSpan.Start,
                Length = d.Location.SourceSpan.Length
            })
            .ToArray();
    }


    public sealed class CodeProblem
    {
        public bool IsError { get; set; }
        public string Message { get; set; } = string.Empty;
        public int Offset { get; set; }
        public int Length { get; set; }
    }
}