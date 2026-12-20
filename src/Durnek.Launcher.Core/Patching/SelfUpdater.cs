// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Diagnostics;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// Replaces the running launcher with the version listed in the manifest.
/// <para>
/// A running .exe cannot be overwritten, but Windows does allow it to be <i>renamed</i>.
/// So the new launcher is built and hash-checked as <c>Launcher.exe.new</c>, the running file is
/// renamed to <c>Launcher.exe.old</c>, the new one takes its name, and it is started. The new
/// launcher removes the <c>.old</c> file on its next start (<see cref="CleanUpPreviousVersion"/>).
/// If any step fails, the old file is renamed back, so a working launcher is always left behind.
/// No separate helper program is needed.
/// </para>
/// To publish a launcher update, include the launcher exe in the release folder; its manifest
/// entry is what this class compares against.
/// </summary>
public static class SelfUpdater
{
    /// <summary>Removes the <c>.old</c> and <c>.new</c> files a previous self-update left behind.</summary>
    public static void CleanUpPreviousVersion(string? selfPath = null)
    {
        string? path = selfPath ?? Environment.ProcessPath;
        if (path is null)
            return;

        foreach (string leftover in new[] { path + ".old", path + ".new" })
        {
            try
            {
                if (File.Exists(leftover))
                    File.Delete(leftover);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The old process may still be closing; tried again next start.
            }
        }
    }

    /// <summary>
    /// Downloads the new launcher, swaps it in and starts it. Returns true when the new launcher
    /// was started, in which case the caller should exit right away.
    /// </summary>
    public static async Task<bool> UpdateAndRestartAsync(PatchEngine engine, ManifestFile launcherEntry, IEnumerable<string> restartArguments, CancellationToken cancellationToken = default)
    {
        string? selfPath = Environment.ProcessPath;
        if (selfPath is null)
            return false;

        string newPath = selfPath + ".new";
        string oldPath = selfPath + ".old";

        if (!await engine.BuildFileAsync(launcherEntry, newPath, null, cancellationToken).ConfigureAwait(false))
            return false;

        try
        {
            if (File.Exists(oldPath))
                File.Delete(oldPath);
            File.Move(selfPath, oldPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(newPath);
            return false;
        }

        try
        {
            File.Move(newPath, selfPath);
            ProcessStartInfo start = new(selfPath) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(selfPath)! };
            foreach (string argument in restartArguments)
                start.ArgumentList.Add(argument);
            if (Process.Start(start) is null)
                throw new IOException("The new launcher did not start.");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            // Put the working launcher back.
            try
            {
                if (File.Exists(selfPath))
                    File.Move(selfPath, newPath, overwrite: true);
                File.Move(oldPath, selfPath);
            }
            catch (Exception restoreError) when (restoreError is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Self-update restore failed: {restoreError.Message}");
            }
            TryDelete(newPath);
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cleaned up on the next start.
        }
    }
}
