// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// A release, as published on the patch server (<c>manifest.json</c>).
/// It lists every file of the app with its size and SHA-256. Large files also list their
/// chunks, so an update only downloads the chunks that changed.
/// See docs/patch-manifest.md for the format.
/// </summary>
public sealed class PatchManifest
{
    /// <summary>The only schema this launcher reads.</summary>
    public const string SchemaV1 = "durnek.manifest.v1";

    /// <summary>Always <see cref="SchemaV1"/>.</summary>
    public string Schema { get; set; } = "";
    /// <summary>Version text for people, for example "1.4.2".</summary>
    public string Version { get; set; } = "";
    /// <summary>Release number that only goes up. A manifest older than the installed release is refused.</summary>
    public long Release { get; set; }
    /// <summary>Channel name, for example "stable".</summary>
    public string Channel { get; set; } = "stable";
    /// <summary>When the manifest was built (ISO 8601, UTC).</summary>
    public string GeneratedAt { get; set; } = "";
    /// <summary>Where whole files are stored, relative to the manifest. Default "files/".</summary>
    public string? FileBaseUrl { get; set; }
    /// <summary>Where chunks are stored, relative to the manifest. Default "chunks/".</summary>
    public string? ChunkBaseUrl { get; set; }
    /// <summary>Every file of the release.</summary>
    public List<ManifestFile> Files { get; set; } = [];

    /// <summary>Sum of all file sizes.</summary>
    public long TotalBytes => Files.Sum(f => f.SizeBytes);
}

/// <summary>One file of a release.</summary>
public sealed class ManifestFile
{
    /// <summary>Path relative to the install folder, forward slashes, for example "Data/world.pak".</summary>
    public string Path { get; set; } = "";
    /// <summary>File size in bytes.</summary>
    public long SizeBytes { get; set; }
    /// <summary>SHA-256 of the whole file.</summary>
    public string Sha256 { get; set; } = "";
    /// <summary>
    /// The file's chunks in order, or null for a file that is downloaded whole.
    /// The sizes add up to <see cref="SizeBytes"/>.
    /// </summary>
    public List<ManifestChunk>? Chunks { get; set; }

    /// <summary>True when the file is stored as chunks.</summary>
    public bool IsChunked => Chunks is { Count: > 0 };
}

/// <summary>One chunk of a file: a piece of it, stored on the server under its own hash.</summary>
public sealed class ManifestChunk
{
    /// <summary>SHA-256 of the chunk's bytes.</summary>
    public string Sha256 { get; set; } = "";
    /// <summary>Chunk size in bytes.</summary>
    public long SizeBytes { get; set; }
}

/// <summary>Reads and checks a manifest. Nothing from a manifest is used unless it passes.</summary>
public static class ManifestParser
{
    /// <summary>Most files a manifest may list.</summary>
    public const int MaxFiles = 500_000;

    /// <summary>Largest chunk accepted (64 MiB).</summary>
    public const long MaxChunkBytes = 64L * 1024 * 1024;

    /// <summary>Result of <see cref="Parse"/>.</summary>
    public sealed record Result(PatchManifest? Manifest, IReadOnlyList<string> Errors)
    {
        /// <summary>True when the manifest can be used.</summary>
        public bool IsValid => Manifest is not null && Errors.Count == 0;
    }

    /// <summary>Parses and validates manifest bytes.</summary>
    public static Result Parse(ReadOnlySpan<byte> utf8Json)
    {
        PatchManifest? manifest;
        try
        {
            manifest = Json.Deserialize<PatchManifest>(utf8Json);
        }
        catch (Exception ex)
        {
            return new Result(null, [$"The manifest is not valid JSON: {ex.Message}"]);
        }

        if (manifest is null)
            return new Result(null, ["The manifest is empty."]);

        List<string> errors = Validate(manifest);
        return errors.Count == 0 ? new Result(manifest, errors) : new Result(null, errors);
    }

    /// <summary>
    /// Checks a manifest: known schema, safe and unique paths, valid hashes, sizes that add up.
    /// Hashes are normalised to lower case.
    /// </summary>
    public static List<string> Validate(PatchManifest manifest)
    {
        List<string> errors = [];

        if (manifest.Schema != PatchManifest.SchemaV1)
            errors.Add($"Unknown manifest schema '{manifest.Schema}'. This launcher reads '{PatchManifest.SchemaV1}'.");
        if (manifest.Release < 0)
            errors.Add("release must be 0 or more.");
        manifest.Files ??= [];
        if (manifest.Files.Count > MaxFiles)
            errors.Add($"The manifest lists more than {MaxFiles} files.");
        foreach (string? baseUrl in new[] { manifest.FileBaseUrl, manifest.ChunkBaseUrl })
        {
            if (baseUrl is not null && (baseUrl.Contains("..") || baseUrl.Contains('\\')))
                errors.Add($"Base URL '{baseUrl}' is not allowed.");
        }

        HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
        foreach (ManifestFile file in manifest.Files)
        {
            if (errors.Count > 20)
                break;

            string label = file.Path ?? "(no path)";
            if (!SafePath.IsSafeRelativePath(file.Path))
            {
                errors.Add($"'{label}': unsafe path.");
                continue;
            }
            if (!paths.Add(file.Path!))
                errors.Add($"'{label}': listed twice.");
            if (SafePath.IsProtected(file.Path!, []))
                errors.Add($"'{label}': the launcher's data folder cannot be patched.");
            if (file.SizeBytes < 0)
                errors.Add($"'{label}': size must be 0 or more.");

            file.Sha256 = file.Sha256?.ToLowerInvariant() ?? "";
            if (!Hashing.IsSha256Hex(file.Sha256))
                errors.Add($"'{label}': sha256 must be 64 hex characters.");

            if (file.Chunks is null)
                continue;
            if (file.Chunks.Count == 0)
            {
                file.Chunks = null; // an empty list means "download whole"
                continue;
            }

            long sum = 0;
            foreach (ManifestChunk chunk in file.Chunks)
            {
                chunk.Sha256 = chunk.Sha256?.ToLowerInvariant() ?? "";
                if (!Hashing.IsSha256Hex(chunk.Sha256))
                {
                    errors.Add($"'{label}': a chunk has an invalid sha256.");
                    break;
                }
                if (chunk.SizeBytes <= 0 || chunk.SizeBytes > MaxChunkBytes)
                {
                    errors.Add($"'{label}': chunk sizes must be between 1 byte and 64 MiB.");
                    break;
                }
                sum += chunk.SizeBytes;
            }
            if (sum != file.SizeBytes && errors.Count == 0)
                errors.Add($"'{label}': chunk sizes add up to {sum}, not {file.SizeBytes}.");
        }

        return errors;
    }
}
