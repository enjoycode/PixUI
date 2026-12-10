using System;
using System.Collections.Generic;
using Microsoft.Agents.AI;

namespace PixUI.Demo.Agent;

internal static class EmbeddedSkillsLoader
{
    internal const string SkillsResourcePrefix = "PixUI.Demo.skills.";

    internal static IEnumerable<AgentSkill> LoadSkills()
    {
        var assembly = typeof(EmbeddedSkillsLoader).Assembly;
        var skillFileNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var resourceFileNames = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith(SkillsResourcePrefix, StringComparison.Ordinal))
                continue;
            var path = resourceName[SkillsResourcePrefix.Length..];
            var separatorIndex = path.IndexOf('.');
            if (separatorIndex <= 0)
                continue;
            var skillName = path[..separatorIndex];
            var resourcePath = path[(separatorIndex + 1)..];
            if (resourcePath.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase))
            {
                skillFileNames[skillName] = resourceName;
                continue;
            }

            if (!resourceFileNames.TryGetValue(skillName, out var resources))
                resourceFileNames[skillName] = resources = [];
            resources.Add(resourceName);
        }

        if (skillFileNames.Count == 0)
            throw new InvalidOperationException(
                $"No embedded skills found. Resource names must start with '{SkillsResourcePrefix}'.");

        foreach (var (skillName, skillFileName) in skillFileNames)
        {
            var skillResources = new List<EmbeddedSkillResource>();
            if (resourceFileNames.TryGetValue(skillName, out var resources))
            {
                foreach (var resourceName in resources)
                    skillResources.Add(new EmbeddedSkillResource(resourceName));
            }

            yield return new EmbeddedSkill(skillFileName, skillResources);
        }
    }

    internal static string GetSkillName(string resourceName)
    {
        var path = resourceName[SkillsResourcePrefix.Length..];
        var separatorIndex = path.IndexOf('.');
        return separatorIndex > 0 ? path[..separatorIndex] : path;
    }

    internal static string GetResourceDisplayName(string resourceName)
    {
        var path = resourceName[SkillsResourcePrefix.Length..];
        var separatorIndex = path.IndexOf('.');
        if (separatorIndex >= 0)
            path = path[(separatorIndex + 1)..];
        var lastDot = path.LastIndexOf('.');
        return lastDot > 0
            ? string.Concat(path[..lastDot].Replace('.', '/'), path[lastDot..])
            : path;
    }
}
