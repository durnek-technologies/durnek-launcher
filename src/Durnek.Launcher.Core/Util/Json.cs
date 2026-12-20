// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Durnek.Launcher.Core.Util;

/// <summary>
/// One place for the JSON settings used across the launcher, so every file
/// (config, theme, extensions, manifest, state) is read and written the same way.
/// </summary>
public static class Json
{
    /// <summary>
    /// Lenient options for files people edit by hand: camelCase names, case-insensitive
    /// matching, comments and trailing commas allowed.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Reads <typeparamref name="T"/> from UTF-8 JSON bytes.</summary>
    public static T? Deserialize<T>(ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize<T>(utf8, Options);

    /// <summary>Reads <typeparamref name="T"/> from a JSON string.</summary>
    public static T? Deserialize<T>(string text) => JsonSerializer.Deserialize<T>(text, Options);

    /// <summary>Writes <paramref name="value"/> as indented JSON.</summary>
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Reads a JSON file, or returns null when it is missing.</summary>
    public static T? ReadFile<T>(string path) where T : class
        => File.Exists(path) ? Deserialize<T>(File.ReadAllBytes(path)) : null;

    /// <summary>
    /// Writes a JSON file through a temporary file and a rename, so a crash never
    /// leaves a half-written file behind.
    /// </summary>
    public static void WriteFileAtomic<T>(string path, T value)
    {
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        string temp = path + ".tmp";
        File.WriteAllText(temp, Serialize(value));
        File.Move(temp, path, overwrite: true);
    }
}
