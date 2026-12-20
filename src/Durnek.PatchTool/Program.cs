// Durnek Launcher - patch tool
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Globalization;
using Durnek.Launcher.Core.Patching;
using Durnek.Launcher.Core.Util;

namespace Durnek.PatchTool;

/// <summary>
/// durnek-patch: build, sign and check releases for the Durnek Launcher.
/// <code>
/// durnek-patch build  &lt;app folder&gt; &lt;release folder&gt; --version 1.2.0 --release 12 [options]
/// durnek-patch keygen &lt;key folder&gt;
/// durnek-patch sign   &lt;manifest.json&gt; &lt;private-key.pem&gt;
/// durnek-patch verify &lt;release folder&gt; [public key]
/// </code>
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            return args.FirstOrDefault()?.ToLowerInvariant() switch
            {
                "build" => Build(args[1..]),
                "keygen" => KeyGen(args[1..]),
                "sign" => Sign(args[1..]),
                "verify" => Verify(args[1..]),
                _ => Help(),
            };
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or FormatException or System.Security.Cryptography.CryptographicException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static int Help()
    {
        Console.WriteLine("""
            durnek-patch - release tool for the Durnek Launcher

              build <app folder> <release folder> --version <text> --release <number> [options]
                  Writes manifest.json, chunks/ and files/ into the release folder.
                  Reuse the same release folder for every version: unchanged chunks are kept.
                  --channel <name>          channel name (default: stable)
                  --chunk-threshold <size>  files from this size are chunked (default: 1MiB)
                  --chunk-avg <size>        average chunk size (default: 1MiB; min = avg/4, max = avg*4)
                  --exclude <pattern>       leave matching files out, e.g. "*.pdb" or "logs/**" (repeatable)
                  --sign <private-key.pem>  also write manifest.json.sig

              keygen <key folder>
                  Creates private-key.pem (keep it secret, never commit it) and public-key.txt
                  (paste into "manifestPublicKey" in config/launcher.json).

              sign <manifest.json> <private-key.pem>
                  Signs an existing manifest.

              verify <release folder> [public key or public-key.txt]
                  Checks the manifest, the signature (when a key is given) and every chunk and file.

            Sizes accept B, KiB, MiB, GiB suffixes (e.g. 512KiB).
            """);
        return 0;
    }

    private static int Build(string[] args)
    {
        if (args.Length < 2)
            return Help();

        Dictionary<string, List<string>> options = ParseOptions(args[2..]);
        string version = Single(options, "version") ?? throw new ArgumentException("--version is required.");
        long release = long.Parse(Single(options, "release") ?? throw new ArgumentException("--release is required."), CultureInfo.InvariantCulture);
        int average = (int)ParseSize(Single(options, "chunk-avg") ?? "1MiB");
        string? keyPath = Single(options, "sign");

        ReleaseBuildOptions build = new()
        {
            InputDirectory = args[0],
            OutputDirectory = args[1],
            Version = version,
            Release = release,
            Channel = Single(options, "channel") ?? "stable",
            ChunkThresholdBytes = ParseSize(Single(options, "chunk-threshold") ?? "1MiB"),
            Chunking = new ChunkerOptions(Math.Max(64, average / 4), average, average * 4),
            Exclude = options.GetValueOrDefault("exclude") ?? [],
            PrivateKeyPem = keyPath is null ? null : File.ReadAllText(keyPath),
        };

        // Refuse to go back in release number by accident.
        string previousManifest = Path.Combine(args[1], "manifest.json");
        if (File.Exists(previousManifest))
        {
            ManifestParser.Result previous = ManifestParser.Parse(File.ReadAllBytes(previousManifest));
            if (previous.IsValid && previous.Manifest!.Release >= release)
                throw new ArgumentException($"--release must be higher than the previous release ({previous.Manifest.Release}). Launchers refuse older releases.");
        }

        ReleaseBuildSummary summary = ReleaseBuilder.Build(build, Console.WriteLine);
        Console.WriteLine();
        Console.WriteLine($"Release {release} ({version}): {summary.Files} files, {ByteFormat.Size(summary.TotalBytes)}");
        Console.WriteLine($"New chunks: {summary.NewChunks}, reused: {summary.ReusedChunks}, new data to upload: {ByteFormat.Size(summary.NewBytes)}");
        Console.WriteLine(summary.IsSigned ? "Signed: manifest.json.sig written." : "Not signed (use --sign to sign).");
        Console.WriteLine("Upload the whole release folder; upload manifest.json (and .sig) last.");
        return 0;
    }

    private static int KeyGen(string[] args)
    {
        if (args.Length < 1)
            return Help();

        Directory.CreateDirectory(args[0]);
        string privatePath = Path.Combine(args[0], "private-key.pem");
        if (File.Exists(privatePath))
            throw new ArgumentException($"{privatePath} already exists. Replacing it would lock out every launcher built with the old public key.");

        (string privatePem, string publicKey) = ManifestSignature.CreateKeyPair();
        File.WriteAllText(privatePath, privatePem);
        File.WriteAllText(Path.Combine(args[0], "public-key.txt"), publicKey + Environment.NewLine);
        Console.WriteLine($"Private key: {privatePath}  (back it up somewhere safe; never commit or upload it)");
        Console.WriteLine($"Public key:  {publicKey}");
        Console.WriteLine("Put the public key in \"manifestPublicKey\" in config/launcher.json.");
        return 0;
    }

    private static int Sign(string[] args)
    {
        if (args.Length < 2)
            return Help();

        byte[] manifest = File.ReadAllBytes(args[0]);
        File.WriteAllText(args[0] + ManifestSignature.Suffix, ManifestSignature.Sign(manifest, File.ReadAllText(args[1])));
        Console.WriteLine($"Wrote {args[0]}{ManifestSignature.Suffix}");
        return 0;
    }

    private static int Verify(string[] args)
    {
        if (args.Length < 1)
            return Help();

        string folder = args[0];
        string manifestPath = Path.Combine(folder, "manifest.json");
        byte[] bytes = File.ReadAllBytes(manifestPath);
        ManifestParser.Result parsed = ManifestParser.Parse(bytes);
        if (!parsed.IsValid)
        {
            foreach (string error in parsed.Errors)
                Console.Error.WriteLine($"manifest: {error}");
            return 1;
        }

        int problems = 0;
        if (args.Length > 1)
        {
            string key = File.Exists(args[1]) ? File.ReadAllText(args[1]).Trim() : args[1];
            string signaturePath = manifestPath + ManifestSignature.Suffix;
            bool ok = File.Exists(signaturePath) && ManifestSignature.Verify(bytes, File.ReadAllText(signaturePath), key);
            Console.WriteLine(ok ? "signature: OK" : "signature: MISSING OR INVALID");
            problems += ok ? 0 : 1;
        }

        PatchManifest manifest = parsed.Manifest!;
        string chunkRoot = Path.Combine(folder, manifest.ChunkBaseUrl ?? "chunks");
        string fileRoot = Path.Combine(folder, manifest.FileBaseUrl ?? "files");
        foreach (ManifestFile file in manifest.Files)
        {
            if (file.IsChunked)
            {
                foreach (ManifestChunk chunk in file.Chunks!)
                {
                    string path = Path.Combine(chunkRoot, chunk.Sha256[..2], chunk.Sha256);
                    if (!File.Exists(path) || Hashing.Sha256File(path) != chunk.Sha256)
                    {
                        Console.Error.WriteLine($"missing or damaged chunk {chunk.Sha256} of {file.Path}");
                        problems++;
                    }
                }
            }
            else
            {
                string path = SafePath.Combine(fileRoot, file.Path);
                if (!File.Exists(path) || Hashing.Sha256File(path) != file.Sha256)
                {
                    Console.Error.WriteLine($"missing or damaged file {file.Path}");
                    problems++;
                }
            }
        }

        Console.WriteLine(problems == 0
            ? $"OK: release {manifest.Release} ({manifest.Version}), {manifest.Files.Count} files, {ByteFormat.Size(manifest.TotalBytes)}"
            : $"{problems} problem(s) found.");
        return problems == 0 ? 0 : 1;
    }

    // --name value pairs; a name may repeat.
    private static Dictionary<string, List<string>> ParseOptions(string[] args)
    {
        Dictionary<string, List<string>> options = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
                throw new ArgumentException($"Unexpected argument '{args[i]}'.");
            string name = args[i][2..];
            if (!options.TryGetValue(name, out List<string>? values))
                options[name] = values = [];
            values.Add(args[++i]);
        }
        return options;
    }

    private static string? Single(Dictionary<string, List<string>> options, string name)
        => options.TryGetValue(name, out List<string>? values) ? values[^1] : null;

    internal static long ParseSize(string text)
    {
        string value = text.Trim();
        long multiplier = 1;
        foreach ((string suffix, long factor) in new[] { ("GiB", 1L << 30), ("MiB", 1L << 20), ("KiB", 1L << 10), ("GB", 1L << 30), ("MB", 1L << 20), ("KB", 1L << 10), ("B", 1L) })
        {
            if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                multiplier = factor;
                value = value[..^suffix.Length];
                break;
            }
        }
        return (long)(double.Parse(value, CultureInfo.InvariantCulture) * multiplier);
    }
}
