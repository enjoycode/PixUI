using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Agents.AI;

namespace PixUI.Demo.Agent;

internal sealed class EmbeddedSkill : AgentSkill
{
    private const string FrontmatterDelimiter = "---";

    private readonly string skillResourceName;
    private readonly List<EmbeddedSkillResource> resourceList;
    private readonly Dictionary<string, EmbeddedSkillResource> resources;

    public EmbeddedSkill(string skillResourceName, IEnumerable<EmbeddedSkillResource> resources)
    {
        this.skillResourceName = skillResourceName;
        resourceList = new List<EmbeddedSkillResource>(resources);
        this.resources = resourceList.ToDictionary(resource => resource.Name, StringComparer.Ordinal);
        var (name, description) = ParseFrontmatter(skillResourceName);
        var skillName = EmbeddedSkillsLoader.GetSkillName(skillResourceName);
        Frontmatter = new AgentSkillFrontmatter(
            string.IsNullOrWhiteSpace(name) ? skillName : name,
            string.IsNullOrWhiteSpace(description) ? skillName : description,
            null);
    }

    public override AgentSkillFrontmatter Frontmatter { get; }

    public override ValueTask<string> GetContentAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(BuildContent(ReadInstructions()));

    public override ValueTask<AgentSkillResource?> GetResourceAsync(string name,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<AgentSkillResource?>(resources.GetValueOrDefault(name));

    private static (string? Name, string? Description) ParseFrontmatter(string skillResourceName)
    {
        string? name = null;
        string? description = null;
        using var reader = OpenResourceReader(skillResourceName);
        if (reader.ReadLine()?.Trim() != FrontmatterDelimiter)
            return (name, description);

        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed == FrontmatterDelimiter)
                break;

            var separatorIndex = trimmed.IndexOf(':');
            if (separatorIndex <= 0)
                continue;

            var key = trimmed[..separatorIndex].Trim();
            var value = trimmed[(separatorIndex + 1)..].Trim();
            if (key == "name")
                name = value;
            else if (key == "description")
                description = value;
        }

        return (name, description);
    }

    private string ReadInstructions()
    {
        using var reader = OpenResourceReader(skillResourceName);
        var firstLine = reader.ReadLine();
        if (firstLine?.Trim() != FrontmatterDelimiter)
            return (firstLine is null ? string.Empty : firstLine + "\n" + reader.ReadToEnd()).Trim();

        var frontmatter = new StringBuilder(firstLine).Append('\n');
        while (reader.ReadLine() is { } line)
        {
            frontmatter.Append(line).Append('\n');
            if (line.Trim() == FrontmatterDelimiter)
                return reader.ReadToEnd().Trim();
        }

        return frontmatter.Append(reader.ReadToEnd()).ToString().Trim();
    }

    private static StreamReader OpenResourceReader(string resourceName)
    {
        var stream = typeof(EmbeddedSkill).Assembly.GetManifestResourceStream(resourceName)!;
        return new StreamReader(stream, Encoding.UTF8);
    }

    private string BuildContent(string instructions)
    {
        var builder = new StringBuilder();
        builder.Append("<name>").Append(EscapeXml(Frontmatter.Name)).Append("</name>\n");
        builder.Append("<description>").Append(EscapeXml(Frontmatter.Description)).Append("</description>\n");
        builder.Append("\n<instructions>\n").Append(EscapeXml(instructions)).Append("\n</instructions>\n");
        builder.Append('\n');
        if (resourceList.Count == 0)
            builder.Append("<available_resources />\n");
        else
        {
            builder.Append("<available_resources>\n");
            foreach (var resource in resourceList)
                builder.Append("  <resource name=").Append('"').Append(resource.Name).Append("/>").Append('\n');
            builder.Append("</available_resources>\n");
        }

        builder.Append("\n<available_scripts />");
        return builder.ToString();
    }

    private static string EscapeXml(string text) => text
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&apos;");
}

internal sealed class EmbeddedSkillResource : AgentSkillResource
{
    private readonly string resourceName;

    public EmbeddedSkillResource(string resourceName)
        : base(EmbeddedSkillsLoader.GetResourceDisplayName(resourceName), description: null)
    {
        this.resourceName = resourceName;
    }

    public override Task<object?> ReadAsync(IServiceProvider? serviceProvider = null,
        CancellationToken cancellationToken = default)
    {
        using var stream = typeof(EmbeddedSkillResource).Assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Task.FromResult<object?>(reader.ReadToEnd());
    }
}
