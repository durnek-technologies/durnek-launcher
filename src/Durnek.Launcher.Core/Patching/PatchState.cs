// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// What the launcher knows about the installed release, kept in <c>.durnek/state.json</c>
/// inside the install folder.
/// <list type="bullet">
/// <item>Which release is installed, so an older manifest is never applied.</item>
/// <item>Each file's size, write time and chunk list. A file whose size and write time did not
/// change since it was verified is not hashed again on a normal start, and its chunks can be
/// reused by the next update.</item>
/// </list>
/// Deleting the file is safe: the next start simply hashes everything once.
/// </summary>
public sealed class PatchState
{
    /// <summary>Installed release number (0 = nothing installed yet).</summary>
    public long Release { get; set; }
    /// <summary>Installed version text.</summary>
    public string Version { get; set; } = "";
    /// <summary>Manifest URL the release came from. A different URL (another channel) may go back in release.</summary>
    public string ManifestUrl { get; set; } = "";
    /// <summary>Verified files by manifest path.</summary>
    public Dictionary<string, InstalledFile> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Loads the state, or an empty one when it is missing or unreadable.</summary>
    public static PatchState Load(string path)
    {
        try
        {
            PatchState? state = Json.ReadFile<PatchState>(path);
            if (state is not null)
            {
                state.Files = new Dictionary<string, InstalledFile>(state.Files ?? [], StringComparer.OrdinalIgnoreCase);
                return state;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // A broken state file only costs one full check.
        }
        return new PatchState();
    }

    /// <summary>Saves the state atomically.</summary>
    public void Save(string path) => Json.WriteFileAtomic(path, this);
}

/// <summary>One verified file.</summary>
public sealed class InstalledFile
{
    /// <summary>Size when verified.</summary>
    public long SizeBytes { get; set; }
    /// <summary>Last write time (UTC ticks) when verified.</summary>
    public long WriteTimeTicks { get; set; }
    /// <summary>SHA-256 when verified.</summary>
    public string Sha256 { get; set; } = "";
    /// <summary>Chunk list of the file, when the manifest had one.</summary>
    public List<ManifestChunk>? Chunks { get; set; }

    /// <summary>True when the file on disk still has the size and write time it had when verified.</summary>
    public bool MatchesDisk(FileInfo info)
        => info.Exists && info.Length == SizeBytes && info.LastWriteTimeUtc.Ticks == WriteTimeTicks;
}
