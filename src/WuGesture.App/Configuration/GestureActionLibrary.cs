using System.Security.Cryptography;
using System.Text;

namespace WuGesture.App.Configuration;

/// <summary>
/// Keeps the top-level action library and the action references on gesture rules / edge actions in
/// sync. Old configurations only contain inline actions; <see cref="Normalize"/> promotes those to
/// library entries and keeps the inline copy as a downgrade-compatible mirror.
/// </summary>
internal static class GestureActionLibrary
{
    public const string IdPrefix = "act_";

    private const char KeySeparator = '\u001f';
    private const char ListSeparator = '\u001e';

    public static void Normalize(GestureConfig config)
    {
        config.Actions ??= [];
        config.Actions = config.Actions.Where(static action => action is not null).ToList();

        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in config.Actions)
        {
            definition.Name = (definition.Name ?? "").Trim();
            NormalizeCommand(definition);
            definition.Id = NormalizeDefinitionId(definition, usedIds);
        }

        var byId = new Dictionary<string, GestureActionDefinition>(StringComparer.Ordinal);
        foreach (var definition in config.Actions)
        {
            byId[definition.Id] = definition;
        }

        var byContent = new Dictionary<string, GestureActionDefinition>(StringComparer.Ordinal);
        foreach (var definition in config.Actions)
        {
            byContent.TryAdd(BuildKey(definition.Name, definition), definition);
        }

        foreach (var rule in config.Rules)
        {
            rule.Action ??= new GestureActionConfig();
            var resolved = Resolve(
                rule.ActionId,
                rule.Action,
                rule.ActionName,
                config.Actions,
                byId,
                byContent,
                usedIds);
            if (resolved is null)
            {
                rule.ActionId = "";
                continue;
            }

            // The binding keeps its own display name; the library entry only owns the command.
            rule.ActionId = resolved.Id;
            CopyCommand(resolved, rule.Action);
        }

        foreach (var action in config.EdgeActions)
        {
            action.Action ??= new GestureActionConfig();
            var resolved = Resolve(
                action.ActionId,
                action.Action,
                action.ActionName,
                config.Actions,
                byId,
                byContent,
                usedIds);
            if (resolved is null)
            {
                action.ActionId = "";
                continue;
            }

            action.ActionId = resolved.Id;
            CopyCommand(resolved, action.Action);
        }
    }

    /// <summary>
    /// Normalises the command fields shared by library entries and inline mirrors.
    /// </summary>
    public static void NormalizeCommand(GestureActionConfig? action)
    {
        if (action is null)
        {
            return;
        }

        action.Type = string.IsNullOrWhiteSpace(action.Type)
            ? GestureConfigContract.ActionTypes.Hotkey
            : action.Type.Trim();
        action.Keys = (action.Keys ?? [])
            .Select(key => (key ?? "").Trim())
            .Where(key => key.Length > 0)
            .ToList();
        action.Operation = (action.Operation ?? "").Trim();
        action.Amount = Math.Min(100, Math.Max(1, action.Amount <= 0 ? 5 : action.Amount));
        action.Path = (action.Path ?? "").Trim();
        action.Arguments = (action.Arguments ?? [])
            .Select(argument => (argument ?? "").Trim())
            .Where(argument => argument.Length > 0)
            .ToList();
        action.ExtensionId = (action.ExtensionId ?? "").Trim();
        action.ExtensionActionId = (action.ExtensionActionId ?? "").Trim();
    }

    public static bool IsEmpty(GestureActionConfig? action)
    {
        return action is null ||
            (((action.Keys?.Count ?? 0) == 0) &&
             (action.Path ?? "").Length == 0 &&
             (action.Operation ?? "").Length == 0 &&
             (action.ExtensionId ?? "").Length == 0);
    }

    private static GestureActionDefinition? Resolve(
        string? actionId,
        GestureActionConfig inlineAction,
        string? inlineName,
        List<GestureActionDefinition> actions,
        Dictionary<string, GestureActionDefinition> byId,
        Dictionary<string, GestureActionDefinition> byContent,
        HashSet<string> usedIds)
    {
        var id = (actionId ?? "").Trim();
        if (id.Length > 0 && byId.TryGetValue(id, out var existing))
        {
            return existing;
        }

        NormalizeCommand(inlineAction);
        if (IsEmpty(inlineAction))
        {
            return null;
        }

        var name = (inlineName ?? "").Trim();
        var key = BuildKey(name, inlineAction);
        if (byContent.TryGetValue(key, out var match))
        {
            return match;
        }

        var definition = new GestureActionDefinition
        {
            Name = name
        };
        CopyCommand(inlineAction, definition);
        definition.Id = CreateId(key, usedIds);
        actions.Add(definition);
        byId[definition.Id] = definition;
        byContent[key] = definition;
        return definition;
    }

    private static string NormalizeDefinitionId(GestureActionDefinition definition, HashSet<string> usedIds)
    {
        var id = (definition.Id ?? "").Trim();
        if (id.Length > 0 && usedIds.Add(id))
        {
            return id;
        }

        return CreateId(BuildKey(definition.Name, definition), usedIds);
    }

    private static string CreateId(string key, HashSet<string> usedIds)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var baseId = IdPrefix + Convert.ToHexString(hash)[..12].ToLowerInvariant();
        var candidate = baseId;
        var suffix = 2;
        while (!usedIds.Add(candidate))
        {
            candidate = $"{baseId}_{suffix++}";
        }

        return candidate;
    }

    private static string BuildKey(string name, GestureActionConfig action)
    {
        var builder = new StringBuilder();
        builder.Append((name ?? "").Trim());
        builder.Append(KeySeparator);
        builder.Append((action.Type ?? "").Trim().ToLowerInvariant());
        builder.Append(KeySeparator);
        builder.AppendJoin(ListSeparator, action.Keys ?? []);
        builder.Append(KeySeparator);
        builder.Append((action.Operation ?? "").Trim().ToLowerInvariant());
        builder.Append(KeySeparator);
        builder.Append(action.Amount);
        builder.Append(KeySeparator);
        builder.Append(action.Path ?? "");
        builder.Append(KeySeparator);
        builder.AppendJoin(ListSeparator, action.Arguments ?? []);
        // 扩展动作的两个标识也进入内容指纹，保证不同扩展动作的库条目不会被误合并。
        builder.Append(KeySeparator);
        builder.Append((action.ExtensionId ?? "").Trim());
        builder.Append(KeySeparator);
        builder.Append((action.ExtensionActionId ?? "").Trim());
        return builder.ToString();
    }

    private static void CopyCommand(GestureActionConfig source, GestureActionConfig target)
    {
        target.Type = source.Type;
        target.Keys = [.. source.Keys];
        target.Operation = source.Operation;
        target.Amount = source.Amount;
        target.Path = source.Path;
        target.Arguments = [.. source.Arguments];
        target.ExtensionId = source.ExtensionId;
        target.ExtensionActionId = source.ExtensionActionId;
    }
}
