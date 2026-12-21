// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

namespace Durnek.Launcher.Core.Configuration;

/// <summary>
/// Owner settings from <c>config/launcher.json</c>: where updates come from, what to start,
/// and how strict the launcher should be. Every property has a sensible default, so a file
/// with only <see cref="ManifestUrl"/> and <see cref="Launch"/> is enough.
/// See docs/configuration.md for the full reference.
/// </summary>
public sealed class LauncherConfig
{
    /// <summary>Name used in the window title when no theme is present.</summary>
    public string ProductName { get; set; } = "Durnek Launcher";

    /// <summary>
    /// URL of the patch manifest (https://, http:// for local testing, file:/// or a plain folder path).
    /// Empty means "no updates": the launcher only starts the app. A <c>manifestUrl</c> inside
    /// launcher-theme.json is used when this is empty.
    /// </summary>
    public string ManifestUrl { get; set; } = "";

    /// <summary>
    /// Optional release channels (for example "stable" and "beta"), each with its own manifest URL.
    /// When set, and the theme enables the channel selector, users can switch between them.
    /// </summary>
    public Dictionary<string, string> Channels { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Channel used on first start when <see cref="Channels"/> is set.</summary>
    public string DefaultChannel { get; set; } = "stable";

    /// <summary>
    /// Base64 public key (SubjectPublicKeyInfo, ECDSA P-256) that manifests must be signed with.
    /// Empty means manifests are not signature-checked; files are still SHA-256 checked.
    /// Create a key pair with <c>durnek-patch keygen</c>.
    /// </summary>
    public string ManifestPublicKey { get; set; } = "";

    /// <summary>Refuse unsigned manifests. Needs <see cref="ManifestPublicKey"/>.</summary>
    public bool RequireSignedManifest { get; set; }

    /// <summary>
    /// Folder the app is installed and patched in, relative to the launcher's folder.
    /// Empty means the launcher's own folder.
    /// </summary>
    public string InstallDirectory { get; set; } = "";

    /// <summary>What the main button starts.</summary>
    public LaunchSettings Launch { get; set; } = new();

    /// <summary>Let the launcher replace itself when the manifest lists a newer launcher exe.</summary>
    public bool SelfUpdate { get; set; } = true;

    /// <summary>Ask before downloading an update. When false, updates start right away.</summary>
    public bool AskBeforeDownload { get; set; } = true;

    /// <summary>Put files back as they were when any file of an update fails.</summary>
    public bool RollbackOnFailure { get; set; } = true;

    /// <summary>Relative paths the patcher never writes or removes (save games, user settings...).</summary>
    public List<string> ProtectedPaths { get; set; } = [];

    /// <summary>Servers shown in the status card (game style). Empty hides the card.</summary>
    public List<StatusCheck> StatusChecks { get; set; } = [];

    /// <summary>How many chunk downloads may run at the same time (1-16).</summary>
    public int MaxParallelDownloads { get; set; } = 6;

    /// <summary>Licence check settings.</summary>
    public LicenseSettings License { get; set; } = new();

    /// <summary>Optional Patreon login for builds hosted on Durnek Hosting (patrons-only channels).</summary>
    public PatreonSettings? Patreon { get; set; }
}

/// <summary>The program the main button starts, and how.</summary>
public sealed class LaunchSettings
{
    /// <summary>Executable relative to the install folder, for example "MyApp.exe" or "bin/Game.exe".</summary>
    public string Path { get; set; } = "";

    /// <summary>Command line passed to the program.</summary>
    public string Arguments { get; set; } = "";

    /// <summary>Working folder relative to the install folder. Empty means the executable's folder.</summary>
    public string WorkingDirectory { get; set; } = "";

    /// <summary>Close the launcher once the program has started.</summary>
    public bool CloseLauncherOnLaunch { get; set; } = true;

    /// <summary>Pass enabled extension flags to the program as <c>--durnek-flag=name</c> arguments.</summary>
    public bool PassFlagsAsArguments { get; set; } = true;
}

/// <summary>One row of the status card.</summary>
public sealed class StatusCheck
{
    /// <summary>Text shown in the row, for example "Login server".</summary>
    public string Label { get; set; } = "";

    /// <summary>"http" (any answer below 500 counts as online) or "tcp" (a connection counts as online).</summary>
    public string Type { get; set; } = "http";

    /// <summary>
    /// URL for http checks, "host:port" for tcp checks. The special value "$manifest"
    /// checks the manifest URL of the current channel.
    /// </summary>
    public string Target { get; set; } = "";
}

/// <summary>
/// Patreon login: players press "Log in with Patreon" and get the channels their tier includes.
/// Works with releases on Durnek Hosting (launcher.mydurnek.com/r/...).
/// </summary>
public sealed class PatreonSettings
{
    /// <summary>The Durnek Hosting project name (the part after /r/ in the manifest URL).</summary>
    public string Project { get; set; } = "";

    /// <summary>The Durnek site that runs the login.</summary>
    public string Site { get; set; } = "https://launcher.mydurnek.com";
}

/// <summary>How the launcher checks <c>durnek-license.json</c>.</summary>
public sealed class LicenseSettings
{
    /// <summary>Check the licence online when the launcher starts. The launcher never stops working because of it.</summary>
    public bool Verify { get; set; } = true;

    /// <summary>Endpoint that confirms a licence file. It answers <c>{ "valid": true | false }</c>.</summary>
    public string VerifyUrl { get; set; } = "https://launcher.mydurnek.com/api/license/verify";

    /// <summary>How long a successful online check is trusted while offline.</summary>
    public int OfflineGraceDays { get; set; } = 30;
}
