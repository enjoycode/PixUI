using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using Xunit.Abstractions;

namespace PixUI.Tests;

public class SourceGeneratorTests
{
    private readonly ITestOutputHelper _testOutputHelper;

    public SourceGeneratorTests(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    private const string StylableWidgetCode =
        """
        namespace PixUI;

        [BindableWidget, StylableWidget("ButtonStyle")]
        public partial class Button<T> : Widget
        {
            [BindableProperty(defaultValue: "12f", validator: "{0} > 0 && {0} < 100", listener: "OnFontSizeChanged")]
            public partial BindableProperty<float> FontSize { get; set; }
            
            [BindableProperty(defaultValue: "13", listener: "OnFontSizeChanged")]
            public partial StyleProperty<int> FontWeight { get; set; }
        }
        """;

    [Fact]
    public void GenerateStylePropertyTest()
    {
        // Create an instance of the source generator.
        var generator = new SourceGenerator();

        // Source generators should be tested using 'GeneratorDriver'.
        var driver = CSharpGeneratorDriver.Create(generator);

        // We need to create a compilation with the required source code.
        var compilation = CSharpCompilation.Create(nameof(SourceGeneratorTests),
            [
                CSharpSyntaxTree.ParseText(StylableWidgetCode)
            ],
            [
                // To support 'System.Attribute' inheritance, add reference to 'System.Private.CoreLib'.
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location)
            ]);

        // Run generators and retrieve all results.
        var runResult = driver.RunGenerators(compilation).GetRunResult();

        // All generated files can be found in 'RunResults.GeneratedTrees'.
        foreach (var syntaxTree in runResult.GeneratedTrees)
        {
            _testOutputHelper.WriteLine(syntaxTree.FilePath);
            _testOutputHelper.WriteLine(syntaxTree.GetText().ToString());
        }

        // Complex generators should be tested using text comparison.
        // Assert.Equal(ExpectedGeneratedClassText, generatedFileSyntax.GetText().ToString(),
        //     ignoreLineEndingDifferences: true);
    }
}