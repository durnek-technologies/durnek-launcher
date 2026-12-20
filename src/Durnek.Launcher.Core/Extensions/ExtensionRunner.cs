// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Diagnostics;
using Durnek.Launcher.Core.Configuration;
using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Extensions;

/// <summary>The UI side of running an extension: questions and messages.</summary>
public interface IExtensionHost
{
    /// <summary>Asks a yes/no question. Returns true for yes.</summary>
    bool Confirm(string title, string question);
    /// <summary>Shows a short message.</summary>
    void Notify(string title, string message);
}

/// <summary>
/// Runs extension actions from extensions.json. Every action is checked again right before it
/// runs (<see cref="ExtensionValidator"/>), and every path must stay inside the install folder.
/// <list type="table">
/// <item><term>open_url</term><description>Opens an http(s) link in the default browser.</description></item>
/// <item><term>launch_exe</term><description>Starts a program from the install folder.</description></item>
/// <item><term>clear_folder</term><description>Empties a cache/log/temp folder (the folder itself stays).</description></item>
/// <item><term>toggle_flag</term><description>Switches a named flag on or off. Flags are stored in .durnek/flags.json and passed to the app as --durnek-flag=name.</description></item>
/// <item><term>run_script</term><description>Runs a .bat/.cmd/.ps1/.exe from mods/, scripts/, hooks/ or tools/.</description></item>
/// </list>
/// </summary>
public sealed class ExtensionRunner(string installDirectory, IExtensionHost host)
{
    private static readonly string[] s_scriptExtensions = [".bat", ".cmd", ".ps1", ".exe"];

    private string FlagsPath => Path.Combine(installDirectory, SafePath.DataFolderName, "flags.json");

    /// <summary>Flags that are currently on.</summary>
    public IReadOnlyCollection<string> GetEnabledFlags()
    {
        try
        {
            return Json.ReadFile<HashSet<string>>(FlagsPath) ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return [];
        }
    }

    /// <summary>True when the flag is on.</summary>
    public bool IsFlagEnabled(string flag) => GetEnabledFlags().Contains(flag, StringComparer.OrdinalIgnoreCase);

    /// <summary>Runs an extension. Problems are shown through the host, never thrown.</summary>
    public void Run(LauncherExtension extension)
    {
        List<string> errors = ExtensionValidator.Validate(extension);
        if (errors.Count > 0)
        {
            host.Notify(extension.Label, "This button is not set up correctly: " + string.Join(" ", errors));
            return;
        }

        ExtensionAction action = extension.Action;
        if (!string.IsNullOrWhiteSpace(action.ConfirmPrompt) && !host.Confirm(extension.Label, action.ConfirmPrompt))
            return;

        try
        {
            switch (action.Type)
            {
                case "open_url":
                    Process.Start(new ProcessStartInfo(action.Target) { UseShellExecute = true });
                    break;
                case "launch_exe":
                    StartProgram(ResolveInside(action.Target), action.Args);
                    break;
                case "run_script":
                    RunScript(ResolveInside(action.Target), action.Args);
                    break;
                case "clear_folder":
                    ClearFolder(ResolveInside(action.Target), extension.Label);
                    break;
                case "toggle_flag":
                    ToggleFlag(action.Target, extension.Label);
                    break;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            host.Notify(extension.Label, $"That did not work: {ex.Message}");
        }
    }

    private string ResolveInside(string target)
    {
        string relative = SafePath.Normalize(target);
        string full = Path.GetFullPath(Path.Combine(installDirectory, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!SafePath.IsInside(installDirectory, full))
            throw new InvalidOperationException("The path leaves the install folder.");
        return full;
    }

    private static void StartProgram(string path, List<string>? args)
    {
        if (!File.Exists(path))
            throw new IOException($"{Path.GetFileName(path)} was not found.");
        if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("launch_exe can only start .exe files.");

        ProcessStartInfo start = new(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        foreach (string arg in args ?? [])
            start.ArgumentList.Add(arg);
        Process.Start(start);
    }

    private static void RunScript(string path, List<string>? args)
    {
        if (!File.Exists(path))
            throw new IOException($"{Path.GetFileName(path)} was not found.");

        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (!s_scriptExtensions.Contains(extension))
            throw new InvalidOperationException("run_script supports .bat, .cmd, .ps1 and .exe files.");

        ProcessStartInfo start;
        if (extension == ".ps1")
        {
            // The user's PowerShell execution policy still applies; it is not bypassed.
            start = new ProcessStartInfo("powershell.exe");
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-File");
            start.ArgumentList.Add(path);
        }
        else if (extension is ".bat" or ".cmd")
        {
            start = new ProcessStartInfo("cmd.exe");
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add(path);
        }
        else
        {
            start = new ProcessStartInfo(path);
        }

        foreach (string arg in args ?? [])
            start.ArgumentList.Add(arg);
        start.UseShellExecute = false;
        start.WorkingDirectory = Path.GetDirectoryName(path)!;
        Process.Start(start);
    }

    private void ClearFolder(string path, string label)
    {
        if (!Directory.Exists(path))
        {
            host.Notify(label, "There was nothing to clear.");
            return;
        }

        int removed = 0, kept = 0;
        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                kept++; // in use
            }
        }

        foreach (string folder in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories).OrderByDescending(f => f.Length))
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // left in place
            }
        }

        host.Notify(label, kept == 0 ? $"Cleared {removed} files." : $"Cleared {removed} files; {kept} were in use and were kept.");
    }

    private void ToggleFlag(string flag, string label)
    {
        HashSet<string> flags = new(GetEnabledFlags(), StringComparer.OrdinalIgnoreCase);
        bool nowOn = flags.Add(flag);
        if (!nowOn)
            flags.Remove(flag);
        Json.WriteFileAtomic(FlagsPath, flags);
        host.Notify(label, $"{label} is now {(nowOn ? "on" : "off")}.");
    }
}
