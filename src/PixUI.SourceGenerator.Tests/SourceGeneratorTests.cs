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

    private const string StyleObjectCode =
        """
        namespace PixUI;

        [StyleObject<Button>]
        public partial class ButtonStyle
        {
            [BindableProperty(defaultValue: "12f", validator: "{0} > 0 && {0} < 100", listener: "OnFontSizeChanged")]
            public partial BindableProperty<float> FontSize { get; set; }
        }";
        """;

    private const string BaseStyleObjectCode =
        """
        namespace PixUI;
        
        [BaseStyleObject("TWidget", "TStyle")]
        public abstract partial class BaseTextStyle<TWidget, TStyle> : Style<TWidget, TStyle>
            where TWidget : Widget where TStyle : BaseTextStyle<TWidget, TStyle>, IStyle<TStyle>, new()
        {
            [BindableProperty(defaultValue: "Theme.FontSize", listener: "OnFontSizeChanged")]
            public partial BindableProperty<float> FontSize { get; set; }
            
            protected abstract void OnFontSizeChanged(TWidget widget);
        }
        """;

    private const string StylableWidgetCode =
        """
        namespace PixUI;

        [StylableWidget<ButtonStyle>, BindableWidget]
        public partial class Button 
        {
            [BindableProperty(defaultValue: "12f", validator: "{0} > 0 && {0} < 100")]
            public partial BindableProperty<float> FontSize { get; set; }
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
                CSharpSyntaxTree.ParseText(StyleObjectCode),
                CSharpSyntaxTree.ParseText(BaseStyleObjectCode),
                CSharpSyntaxTree.ParseText(StylableWidgetCode)
            ],
            [
                // To support 'System.Attribute' inheritance, add reference to 'System.Private.CoreLib'.
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location)
            ]);

        // Run generators and retrieve all results.
        var runResult = driver.RunGenerators(compilation).GetRunResult();

        // All generated files can be found in 'RunResults.GeneratedTrees'.
        var generatedStyleObject = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("ButtonStyle.g.cs"));
        _testOutputHelper.WriteLine(generatedStyleObject.GetText().ToString());
        var generatedBaseStyleObject = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("BaseTextStyle.g.cs"));
        _testOutputHelper.WriteLine(generatedBaseStyleObject.GetText().ToString());
        var generatedStylableObject = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("Button.g.cs"));
        _testOutputHelper.WriteLine(generatedStylableObject.GetText().ToString());

        // Complex generators should be tested using text comparison.
        // Assert.Equal(ExpectedGeneratedClassText, generatedFileSyntax.GetText().ToString(),
        //     ignoreLineEndingDifferences: true);
    }
}