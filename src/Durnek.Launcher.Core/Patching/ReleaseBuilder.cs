// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Patching;

/// <summary>Settings for <see cref="ReleaseBuilder"/>.</summary>
public sealed class ReleaseBuildOptions
{
    /// <summary>Folder with the finished app, exactly as users should have it.</summary>
    public required string InputDirectory { get; init; }
    /// <summary>Folder to write manifest.json, chunks/ and files/ into. Reuse it for every release.</summary>
    public required string OutputDirectory { get; init; }
    /// <summary>Version text, for example "1.4.2".</summary>
    public required string Version { get; init; }
    /// <summary>Release number; must be higher than the previous one.</summary>
    public required long Release { get; init; }
    /// <summary>Channel name.</summary>
    public string Channel { get; init; } = "stable";
    /// <summary>Files from this size up are split into chunks; smaller ones are stored whole.</summary>
    public long ChunkThresholdBytes { get; init; } = 1024 * 1024;
    /// <summary>Chunk sizes.</summary>
    public ChunkerOptions Chunking { get; init; } = ChunkerOptions.Default;
    /// <summary>Path patterns to leave out ("*.pdb", "logs/*"). Matched against the relative path.</summary>
    public IReadOnlyList<string> Exclude { get; init; } = [];
    /// <summary>PEM private key to sign the manifest with; null for no signature.</summary>
    public string? PrivateKeyPem { get; init; }
}

/// <summary>Numbers from a build, for the tool's summary.</summary>
/// <param name="Files">Files in the release.</param>
/// <param name="TotalBytes">Size of the release.</param>
/// <param name="NewChunks">Chunks written this time.</param>
/// <param name="ReusedChunks">Chunks that were already in the output folder.</param>
/// <param name="NewBytes">Bytes written to the output folder this time.</param>
/// <param name="IsSigned">A signature was written.</param>
public sealed record ReleaseBuildSummary(int Files, long TotalBytes, int NewChunks, int ReusedChunks, long NewBytes, bool IsSigned);

/// <summary>
/// Turns a folder with a finished app into a release the launcher can download:
/// <code>
/// output/
///   manifest.json        every file, its size, SHA-256 and chunk list
///   manifest.json.sig    optional signature
///   chunks/ab/abcdef...  each chunk once, named by its SHA-256
///   files/...            small files, stored whole
/// </code>
/// Upload the output folder to any static host (Cloudflare R2, S3, a web server). Chunks are named by
/// their content, so old chunks never change and new releases only add files.
/// </summary>
public static class ReleaseBuilder
{
    /// <summary>Builds a release. Progress messages go to <paramref name="log"/>.</summary>
    public static ReleaseBuildSummary Build(ReleaseBuildOptions options, Action<string>? log = null)
    {
        if (!Directory.Exists(options.InputDirectory))
            throw new DirectoryNotFoundException($"Input folder '{options.InputDirectory}' does not exist.");

        string input = Path.GetFullPath(options.InputDirectory);
        string output = Path.GetFullPath(options.OutputDirectory);
        if (SafePath.IsInside(input, output) || SafePath.IsInside(output, input))
            throw new ArgumentException("The input and output folders must not contain each other.");

        Directory.CreateDirectory(output);
        string chunkRoot = Path.Combine(output, "chunks");
        string fileRoot = Path.Combine(output, "files");

        PatchManifest manifest = new()
        {
            Schema = PatchManifest.SchemaV1,
            Version = options.Version,
            Release = options.Release,
            Channel = options.Channel,
            GeneratedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture),
        };

        int newChunks = 0, reusedChunks = 0;
        long newBytes = 0;

        foreach (string fullPath in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
        {
            string relative = Path.GetRelativePath(input, fullPath).Replace('\\', '/');
            if (IsExcluded(relative, options.Exclude))
                continue;
            if (!SafePath.IsSafeRelativePath(relative) || SafePath.IsProtected(relative, []))
            {
                log?.Invoke($"skipped  {relative} (name not allowed in a manifest)");
                continue;
            }

            FileInfo info = new(fullPath);
            ManifestFile entry = new() { Path = relative, SizeBytes = info.Length, Sha256 = Hashing.Sha256File(fullPath) };

            if (info.Length >= options.ChunkThresholdBytes)
            {
                entry.Chunks = [];
                using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
                foreach (ChunkInfo chunk in Chunker.Split(stream, options.Chunking))
                {
                    entry.Chunks.Add(new ManifestChunk { Sha256 = chunk.Sha256, SizeBytes = chunk.Length });
                    string chunkPath = Path.Combine(chunkRoot, chunk.Sha256[..2], chunk.Sha256);
                    if (File.Exists(chunkPath) && new FileInfo(chunkPath).Length == chunk.Length)
                    {
                        reusedChunks++;
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(chunkPath)!);
                    using FileStream source = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    source.Position = chunk.Offset;
                    byte[] data = new byte[chunk.Length];
                    source.ReadExactly(data);
                    File.WriteAllBytes(chunkPath, data);
                    newChunks++;
                    newBytes += chunk.Length;
                }
                log?.Invoke($"chunked  {relative} ({entry.Chunks.Count} chunks)");
            }
            else
            {
                string target = SafePath.Combine(fileRoot, relative);
                if (!File.Exists(target) || Hashing.Sha256File(target) != entry.Sha256)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(fullPath, target, overwrite: true);
                    newBytes += info.Length;
                }
                log?.Invoke($"whole    {relative}");
            }

            manifest.Files.Add(entry);
        }

        // Manifest first, signature second: the launcher retries briefly when it sees a mismatch.
        string manifestPath = Path.Combine(output, "manifest.json");
        byte[] manifestBytes = System.Text.Encoding.UTF8.GetBytes(Json.Serialize(manifest));
        File.WriteAllBytes(manifestPath, manifestBytes);

        bool signed = false;
        string signaturePath = manifestPath + ManifestSignature.Suffix;
        if (!string.IsNullOrWhiteSpace(options.PrivateKeyPem))
        {
            File.WriteAllText(signaturePath, ManifestSignature.Sign(manifestBytes, options.PrivateKeyPem));
            signed = true;
        }
        else if (File.Exists(signaturePath))
        {
            // A signature from an earlier build would not match this manifest.
            File.Move(signaturePath, signaturePath + ".previous", overwrite: true);
        }

        return new ReleaseBuildSummary(manifest.Files.Count, manifest.TotalBytes, newChunks, reusedChunks, newBytes, signed);
    }

    /// <summary>Simple wildcard match: "*" matches anything except "/", "**" matches anything.</summary>
    public static bool IsExcluded(string relativePath, IEnumerable<string> patterns)
    {
        foreach (string pattern in patterns)
        {
            string regex = "^" + System.Text.RegularExpressions.Regex.Escape(SafePath.Normalize(pattern))
                .Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]") + "$";
            if (System.Text.RegularExpressions.Regex.IsMatch(relativePath, regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }
}
