// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Security.Cryptography;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// SHA-256 helpers. Every hash in a manifest is 64 lowercase hex characters.
/// A hash is a fingerprint of the bytes: if one byte changes, the hash changes,
/// so comparing hashes proves a file is exactly the one that was published.
/// </summary>
public static class Hashing
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>SHA-256 of a byte span as lowercase hex.</summary>
    public static string Sha256Hex(ReadOnlySpan<byte> data) => ToHex(SHA256.HashData(data));

    /// <summary>SHA-256 of a whole file as lowercase hex.</summary>
    public static string Sha256File(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
        return ToHex(SHA256.HashData(stream));
    }

    /// <summary>SHA-256 of a whole file, reading asynchronously.</summary>
    public static async Task<string> Sha256FileAsync(string path, CancellationToken cancellationToken = default)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan | FileOptions.Asynchronous);
        return ToHex(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>True for 64 lowercase hex characters.</summary>
    public static bool IsSha256Hex(string? value)
    {
        if (value is null || value.Length != 64)
            return false;
        foreach (char c in value)
        {
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
                return false;
        }
        return true;
    }

    /// <summary>Lowercase hex of a hash.</summary>
    public static string ToHex(byte[] hash) => Convert.ToHexStringLower(hash);
}
