// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Globalization;

namespace Durnek.Launcher.Core.Util;

/// <summary>Human-readable sizes and durations for the UI.</summary>
public static class ByteFormat
{
    private static readonly string[] s_units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>Formats a byte count in the unit that fits, for example "3.31 MB".</summary>
    public static string Size(long bytes)
    {
        if (bytes <= 0)
            return "0 B";

        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < s_units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        string format = unit == 0 ? "0" : value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + s_units[unit];
    }

    /// <summary>Formats a remaining time as "1h 04m", "4m 12s" or "35s".</summary>
    public static string Duration(TimeSpan time)
    {
        if (time.TotalHours >= 1)
            return $"{(int)time.TotalHours}h {time.Minutes:00}m";
        if (time.TotalMinutes >= 1)
            return $"{time.Minutes}m {time.Seconds:00}s";
        return $"{Math.Max(0, time.Seconds)}s";
    }
}
