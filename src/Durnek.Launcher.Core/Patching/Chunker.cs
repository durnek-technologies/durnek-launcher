// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Security.Cryptography;

namespace Durnek.Launcher.Core.Patching;

/// <summary>A piece of a file found by <see cref="Chunker"/>.</summary>
/// <param name="Offset">Where the chunk starts in the file.</param>
/// <param name="Length">Chunk size in bytes.</param>
/// <param name="Sha256">SHA-256 of the chunk.</param>
public readonly record struct ChunkInfo(long Offset, int Length, string Sha256);

/// <summary>Chunk size limits for <see cref="Chunker"/>.</summary>
/// <param name="MinSize">Smallest chunk (except the last one of a file).</param>
/// <param name="AverageSize">Target average size, rounded to a power of two.</param>
/// <param name="MaxSize">Largest chunk.</param>
public sealed record ChunkerOptions(int MinSize = 256 * 1024, int AverageSize = 1024 * 1024, int MaxSize = 4 * 1024 * 1024)
{
    /// <summary>Default sizes: 256 KiB / 1 MiB / 4 MiB.</summary>
    public static ChunkerOptions Default { get; } = new();

    /// <summary>Throws when the sizes do not make sense.</summary>
    public void Validate()
    {
        if (MinSize < 64 || AverageSize <= MinSize || MaxSize <= AverageSize || MaxSize > ManifestParser.MaxChunkBytes)
            throw new ArgumentException("Chunk sizes must satisfy 64 <= min < average < max <= 64 MiB.");
    }
}

/// <summary>
/// Content-defined chunking (a FastCDC-style "gear" rolling hash).
/// <para>
/// The file is cut where the content itself says so, not every N bytes. If a developer inserts
/// a few bytes near the start of a big file, only the chunks around the change are new; every
/// later chunk keeps its boundaries and hash, so users do not download them again.
/// </para>
/// The launcher never runs this: it only needs the chunk list in the manifest. The patch tool
/// uses it to build releases.
/// </summary>
public static class Chunker
{
    private static readonly ulong[] s_gear = CreateGearTable();

    /// <summary>Splits a stream into chunks and hashes each one.</summary>
    public static IEnumerable<ChunkInfo> Split(Stream stream, ChunkerOptions? options = null)
    {
        ChunkerOptions o = options ?? ChunkerOptions.Default;
        o.Validate();

        byte[] buffer = new byte[o.MaxSize * 2];
        int length = 0;
        int position = 0;
        long offset = 0;
        bool endOfStream = false;

        while (true)
        {
            // Keep at least MaxSize bytes ahead of the cursor so a cut point can always be found.
            if (!endOfStream && length - position < o.MaxSize)
            {
                Buffer.BlockCopy(buffer, position, buffer, 0, length - position);
                length -= position;
                position = 0;
                while (length < buffer.Length)
                {
                    int read = stream.Read(buffer, length, buffer.Length - length);
                    if (read <= 0)
                    {
                        endOfStream = true;
                        break;
                    }
                    length += read;
                }
            }

            int available = length - position;
            if (available == 0)
                yield break;

            int cut = FindCutPoint(buffer.AsSpan(position, available), o);
            string hash = Hashing.ToHex(SHA256.HashData(buffer.AsSpan(position, cut)));
            yield return new ChunkInfo(offset, cut, hash);

            position += cut;
            offset += cut;
        }
    }

    /// <summary>Splits a file into chunks.</summary>
    public static List<ChunkInfo> SplitFile(string path, ChunkerOptions? options = null)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
        return Split(stream, options).ToList();
    }

    /// <summary>Length of the next chunk at the start of <paramref name="data"/>.</summary>
    internal static int FindCutPoint(ReadOnlySpan<byte> data, ChunkerOptions o)
    {
        int n = data.Length;
        if (n <= o.MinSize)
            return n;

        int bits = (int)Math.Round(Math.Log2(o.AverageSize));
        ulong maskSmall = (1UL << (bits + 1)) - 1; // harder to match: discourages chunks below the average
        ulong maskLarge = (1UL << (bits - 1)) - 1; // easier to match: discourages chunks above the average

        int end = Math.Min(n, o.MaxSize);
        int normal = Math.Min(o.AverageSize, end);
        ulong fingerprint = 0;
        int i = o.MinSize;

        for (; i < normal; i++)
        {
            fingerprint = (fingerprint << 1) + s_gear[data[i]];
            if ((fingerprint & maskSmall) == 0)
                return i + 1;
        }
        for (; i < end; i++)
        {
            fingerprint = (fingerprint << 1) + s_gear[data[i]];
            if ((fingerprint & maskLarge) == 0)
                return i + 1;
        }

        return end;
    }

    // 256 pseudo-random values from SplitMix64 with a fixed seed. The seed must never change:
    // the same file must always give the same chunks, or every user would re-download everything.
    private static ulong[] CreateGearTable()
    {
        ulong state = 0x4455524E454B3031UL; // "DURNEK01"
        ulong[] table = new ulong[256];
        for (int i = 0; i < table.Length; i++)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            table[i] = z ^ (z >> 31);
        }
        return table;
    }
}
