// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

namespace Durnek.Launcher.Core.Util;

/// <summary>
/// Path checks shared by the patcher and the extension runner. Anything that comes from a
/// downloaded or hand-edited file is treated as untrusted and must stay inside the install folder.
/// </summary>
public static class SafePath
{
    /// <summary>Name of the folder the launcher keeps its own data in, inside the install folder.</summary>
    public const string DataFolderName = ".durnek";

    private static readonly char[] s_invalidNameChars = Path.GetInvalidFileNameChars();

    /// <summary>
    /// True when <paramref name="relativePath"/> is a clean relative path that uses forward slashes:
    /// no drive letters, no leading slash, no backslashes, no "." or ".." parts, no invalid characters.
    /// This is the only path form allowed in a patch manifest.
    /// </summary>
    public static bool IsSafeRelativePath(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath) || relativePath.Length > 1024)
            return false;
        if (relativePath.Contains('\\') || relativePath.Contains(':') || relativePath.StartsWith('/'))
            return false;

        foreach (string part in relativePath.Split('/'))
        {
            if (part.Length == 0 || part == "." || part == ".." || part.IndexOfAny(s_invalidNameChars) >= 0)
                return false;
            // Windows ignores trailing dots and spaces, which could make two names point at one file.
            if (part.EndsWith('.') || part.EndsWith(' '))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Turns a manifest path into a full local path under <paramref name="root"/>, and checks the
    /// result really is inside it. Throws when it is not.
    /// </summary>
    public static string Combine(string root, string relativePath)
    {
        if (!IsSafeRelativePath(relativePath))
            throw new InvalidOperationException($"Unsafe path '{relativePath}'.");

        string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(root));
        string full = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Path '{relativePath}' leaves the install folder.");

        return full;
    }

    /// <summary>True when <paramref name="fullPath"/> is <paramref name="root"/> itself or below it.</summary>
    public static bool IsInside(string root, string fullPath)
    {
        string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(root));
        string candidate = Path.GetFullPath(fullPath);
        return candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
            || string.Equals(EnsureTrailingSeparator(candidate), fullRoot, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when <paramref name="relativePath"/> equals, or lies below, one of the protected paths.
    /// Protected paths (for example save games or user settings) are never written or removed.
    /// Matching ignores case and slash direction; a trailing slash is optional.
    /// </summary>
    public static bool IsProtected(string relativePath, IEnumerable<string> protectedPaths)
    {
        string candidate = Normalize(relativePath);
        foreach (string entry in protectedPaths)
        {
            string prot = Normalize(entry);
            if (prot.Length == 0)
                continue;
            if (string.Equals(candidate, prot, StringComparison.OrdinalIgnoreCase)
                || candidate.StartsWith(prot + "/", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        // The launcher's own data folder is always off limits to manifests.
        return candidate.Equals(DataFolderName, StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(DataFolderName + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Forward slashes, no leading "./" or "/", no trailing slash.</summary>
    public static string Normalize(string path)
    {
        string result = path.Trim().Replace('\\', '/');
        while (result.StartsWith("./", StringComparison.Ordinal))
            result = result[2..];
        return result.Trim('/');
    }

    private static string EnsureTrailingSeparator(string path)
        => path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
}
