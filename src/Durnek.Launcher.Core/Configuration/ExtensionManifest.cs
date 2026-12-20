// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Text.RegularExpressions;

namespace Durnek.Launcher.Core.Configuration;

/// <summary>
/// <c>extensions.json</c> from the designer: extra buttons and hooks. The format and the safety
/// rules match the website's <c>src/utils/extensionsSchema.ts</c>. The launcher checks every entry
/// again on load, because the file can be edited by hand after export.
/// </summary>
public sealed class ExtensionManifest
{
    /// <summary>Schema version, "1.0.0".</summary>
    public string SchemaVersion { get; set; } = "1.0.0";
    /// <summary>When the designer wrote the file.</summary>
    public string GeneratedAt { get; set; } = "";
    /// <summary>At most 16 extensions.</summary>
    public List<LauncherExtension> Extensions { get; set; } = [];
}

/// <summary>One button or hook.</summary>
public sealed class LauncherExtension
{
    /// <summary>2-48 letters, digits, dashes or underscores.</summary>
    public string Id { get; set; } = "";
    /// <summary>Button text, at most 28 characters.</summary>
    public string Label { get; set; } = "";
    /// <summary>Tooltip, at most 160 characters.</summary>
    public string Description { get; set; } = "";
    /// <summary>header_tab | dock_button | sidebar_widget.</summary>
    public string Placement { get; set; } = "dock_button";
    /// <summary>Disabled extensions are not shown.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>What happens on click.</summary>
    public ExtensionAction Action { get; set; } = new();
}

/// <summary>What an extension does.</summary>
public sealed class ExtensionAction
{
    /// <summary>open_url | launch_exe | clear_folder | toggle_flag | run_script.</summary>
    public string Type { get; set; } = "";
    /// <summary>URL, relative path or flag name, depending on <see cref="Type"/>.</summary>
    public string Target { get; set; } = "";
    /// <summary>Arguments for launch_exe and run_script (at most 8).</summary>
    public List<string>? Args { get; set; }
    /// <summary>Question asked before the action runs.</summary>
    public string? ConfirmPrompt { get; set; }
}

/// <summary>Safety checks for extensions, mirroring the website rules.</summary>
public static partial class ExtensionValidator
{
    /// <summary>Folders clear_folder may empty (first path segment).</summary>
    public static readonly string[] ClearRoots = ["cache", "shadercache", "logs", "temp", "tmp", "crashdumps"];

    /// <summary>Folders run_script may run from (first path segment).</summary>
    public static readonly string[] ScriptRoots = ["mods", "scripts", "hooks", "tools"];

    private static readonly string[] s_actionTypes = ["open_url", "launch_exe", "clear_folder", "toggle_flag", "run_script"];
    private static readonly string[] s_placements = ["header_tab", "dock_button", "sidebar_widget"];
    private static readonly string[] s_protectedSegments =
    [
        "saves", "save", "savedata", "profiles", "userdata", "secrets", ".env", ".git",
        "windows", "system32", ".durnek", "config",
    ];

    [GeneratedRegex("^[a-z0-9_-]{2,48}$", RegexOptions.IgnoreCase)]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9_.-]{2,40}$", RegexOptions.IgnoreCase)]
    private static partial Regex FlagPattern();

    [GeneratedRegex("[;&|`$<>]")]
    private static partial Regex ShellCharacters();

    /// <summary>Checks one extension. Returns the problems found; empty means it is safe to show.</summary>
    public static List<string> Validate(LauncherExtension extension)
    {
        List<string> errors = [];

        if (!IdPattern().IsMatch(extension.Id ?? ""))
            errors.Add("id must be 2-48 alphanumeric, dash, or underscore characters.");
        if (string.IsNullOrWhiteSpace(extension.Label) || extension.Label.Trim().Length > 28)
            errors.Add("label is required and must be 28 characters or fewer.");
        if ((extension.Description ?? "").Length > 160)
            errors.Add("description must be 160 characters or fewer.");
        if (!s_placements.Contains(extension.Placement))
            errors.Add("placement must be \"header_tab\", \"dock_button\", or \"sidebar_widget\".");

        ExtensionAction action = extension.Action ?? new ExtensionAction();
        string target = action.Target?.Trim() ?? "";

        if (action.Args is { } args && (args.Count > 8 || args.Any(a => a is null || ShellCharacters().IsMatch(a))))
            errors.Add("args may hold at most 8 entries without shell characters.");

        switch (action.Type)
        {
            case "open_url":
                if (!Uri.TryCreate(target, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                    errors.Add("Target must be a valid http(s) URL.");
                break;

            case "toggle_flag":
                if (!FlagPattern().IsMatch(target))
                    errors.Add("toggle_flag target must be a clean flag name (e.g. safe_mode).");
                break;

            case "launch_exe":
            case "clear_folder":
            case "run_script":
                string? reason = CheckPath(target);
                if (reason is not null)
                {
                    errors.Add(reason);
                }
                else if (action.Type == "clear_folder" && !ClearRoots.Contains(FirstSegment(target)))
                {
                    errors.Add($"clear_folder only permits whitelisted folders ({string.Join(", ", ClearRoots)}).");
                }
                else if (action.Type == "run_script" && !ScriptRoots.Contains(FirstSegment(target)))
                {
                    errors.Add($"run_script only permits approved roots ({string.Join(", ", ScriptRoots)}).");
                }
                break;

            default:
                errors.Add("action.type must be one of open_url, launch_exe, clear_folder, toggle_flag, or run_script.");
                break;
        }

        return errors;
    }

    /// <summary>
    /// Keeps the valid, enabled extensions (at most 16, unique ids) and reports the rest.
    /// </summary>
    public static List<LauncherExtension> FilterValid(ExtensionManifest manifest, List<string> warnings)
    {
        List<LauncherExtension> result = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (LauncherExtension extension in manifest.Extensions ?? [])
        {
            if (result.Count >= 16)
            {
                warnings.Add("extensions.json: only the first 16 extensions are used.");
                break;
            }

            List<string> errors = Validate(extension);
            if (errors.Count > 0)
            {
                warnings.Add($"extensions.json: '{extension.Id}' was skipped: {string.Join(" ", errors)}");
                continue;
            }
            if (!seen.Add(extension.Id))
            {
                warnings.Add($"extensions.json: duplicate id '{extension.Id}' was skipped.");
                continue;
            }
            if (extension.Enabled)
                result.Add(extension);
        }

        return result;
    }

    /// <summary>Null when the relative path is allowed, otherwise the reason it is not.</summary>
    public static string? CheckPath(string rawPath)
    {
        string trimmed = rawPath.Trim();
        if (trimmed.Length == 0)
            return "Path cannot be empty.";

        string normalized = trimmed.Replace('\\', '/');
        if (normalized.Contains(".."))
            return "Parent directory traversal (\"..\") is blocked.";
        if (Regex.IsMatch(normalized, "^[a-z]:", RegexOptions.IgnoreCase) || normalized.StartsWith("//", StringComparison.Ordinal))
            return "Absolute drive or UNC paths are blocked.";
        if (normalized.StartsWith('/') && !normalized.StartsWith("/mods", StringComparison.OrdinalIgnoreCase))
            return "Use relative paths inside your install folder (only /mods alias is allowed).";
        if (ShellCharacters().IsMatch(trimmed))
            return "Shell injection characters are blocked.";

        foreach (string part in normalized.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            string lower = part.ToLowerInvariant();
            string withoutExtension = Regex.Replace(lower, @"\.(cs|dll|exe|json|key)$", "");
            if (s_protectedSegments.Contains(lower) || s_protectedSegments.Contains(withoutExtension))
                return $"Protected path segment \"{part}\" cannot be accessed by extensions.";
        }

        return null;
    }

    /// <summary>First folder of a relative path, lower case.</summary>
    public static string FirstSegment(string path)
        => path.Replace('\\', '/').TrimStart('/').Split('/')[0].ToLowerInvariant();
}
