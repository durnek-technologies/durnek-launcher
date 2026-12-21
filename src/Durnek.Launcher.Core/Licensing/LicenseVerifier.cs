// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Licensing;

/// <summary>
/// <c>durnek-license.json</c> as written by the launcher.mydurnek.com export.
/// The signature is an HMAC made with a secret that only the website has, so the launcher cannot
/// check it by itself: it asks the website (<see cref="LicenseVerifier"/>).
/// </summary>
public sealed class LicenseFile
{
    /// <summary>Licence id.</summary>
    public string LicenseId { get; set; } = "";
    /// <summary>Product name.</summary>
    public string Product { get; set; } = "";
    /// <summary>Who bought it (e-mail or account id).</summary>
    public string Licensee { get; set; } = "";
    /// <summary>Issue time (ISO 8601).</summary>
    public string IssuedAt { get; set; } = "";
    /// <summary>Link to the terms.</summary>
    public string Terms { get; set; } = "";
    /// <summary>
    /// "free" (free export: AGPL-3.0, the launcher shows a "Powered by Durnek" badge) or
    /// "commercial" (paid export: no badge). Files from before tiers existed have none and were all paid.
    /// </summary>
    public string? Tier { get; set; }
    /// <summary>True when the file claims the commercial tier (or predates tiers).</summary>
    public bool ClaimsCommercial => Tier is null || string.Equals(Tier, "commercial", StringComparison.OrdinalIgnoreCase);
    /// <summary>HMAC-SHA256 hex signature from the website.</summary>
    public string Signature { get; set; } = "";
}

/// <summary>What the licence check found.</summary>
public enum LicenseState
{
    /// <summary>No durnek-license.json: the build is used under the AGPL-3.0.</summary>
    Unlicensed,
    /// <summary>The website confirmed the licence.</summary>
    Valid,
    /// <summary>Offline, but the licence was confirmed recently (within the grace period).</summary>
    ValidOffline,
    /// <summary>Offline and never (or not recently) confirmed. Checked again next start.</summary>
    Unverified,
    /// <summary>The website says the licence is not valid (edited, or refunded).</summary>
    Invalid,
    /// <summary>Checking is switched off in launcher.json.</summary>
    NotChecked,
}

/// <summary>Result of a licence check.</summary>
/// <param name="State">What was found.</param>
/// <param name="License">The licence file, when there is one.</param>
public sealed record LicenseStatus(LicenseState State, LicenseFile? License)
{
    /// <summary>
    /// True when a commercial licence was confirmed (online, or recently and now offline), or when the
    /// owner switched checking off and the file claims the commercial tier.
    /// </summary>
    public bool IsCommercial => License?.ClaimsCommercial == true
        && State is LicenseState.Valid or LicenseState.ValidOffline or LicenseState.NotChecked;

    /// <summary>
    /// Free exports and unconfirmed licences show a small "Powered by Durnek" badge. It never blocks anything.
    /// </summary>
    public bool ShowPoweredByBadge => !IsCommercial;

    /// <summary>Short text for the UI.</summary>
    public string Describe() => State switch
    {
        LicenseState.Valid or LicenseState.ValidOffline when License?.ClaimsCommercial != true => "Free licence (AGPL-3.0)",
        LicenseState.Valid => $"Commercial licence - {License?.Licensee}",
        LicenseState.ValidOffline => $"Commercial licence (offline) - {License?.Licensee}",
        LicenseState.Unverified => "Licence not verified yet (offline)",
        LicenseState.Invalid => "Licence could not be confirmed",
        LicenseState.NotChecked => License is null ? "Open-source build (AGPL-3.0)" : $"Licensed to {License.Licensee}",
        _ => "Open-source build (AGPL-3.0)",
    };
}

/// <summary>
/// Confirms <c>durnek-license.json</c> with the website and remembers the answer.
/// <para>
/// The launcher is open source, so this is not copy protection and it never stops the launcher
/// from working: it only shows whether the commercial licence applies. A confirmed licence is
/// remembered in <c>.durnek/license-check.json</c> and trusted offline for
/// <see cref="Configuration.LicenseSettings.OfflineGraceDays"/> days.
/// </para>
/// Endpoint contract (functions/api/license/verify.ts on the website): POST the licence JSON
/// (licenseId, product, licensee, issuedAt, terms, signature); the answer is
/// <c>{ "valid": true | false }</c>.
/// </summary>
public sealed class LicenseVerifier(HttpClient httpClient, string verifyUrl, string cachePath, int offlineGraceDays)
{
    /// <summary>Reads the licence file and checks it. Never throws.</summary>
    public async Task<LicenseStatus> CheckAsync(string licensePath, bool verifyOnline, CancellationToken cancellationToken = default)
    {
        LicenseFile? license;
        byte[] raw;
        try
        {
            if (!File.Exists(licensePath))
                return new LicenseStatus(LicenseState.Unlicensed, null);
            raw = await File.ReadAllBytesAsync(licensePath, cancellationToken).ConfigureAwait(false);
            license = Json.Deserialize<LicenseFile>(raw);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return new LicenseStatus(LicenseState.Invalid, null);
        }

        if (license is null || string.IsNullOrWhiteSpace(license.LicenseId) || string.IsNullOrWhiteSpace(license.Signature))
            return new LicenseStatus(LicenseState.Invalid, license);
        if (!verifyOnline)
            return new LicenseStatus(LicenseState.NotChecked, license);

        // The cache is tied to the exact licence file, so editing the file invalidates it.
        string fingerprint = Patching.Hashing.Sha256Hex(raw);
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(verifyUrl, new VerifyRequest(license), cancellationToken).ConfigureAwait(false);
            VerifyResponse? answer = await response.Content.ReadFromJsonAsync<VerifyResponse>(cancellationToken).ConfigureAwait(false);

            // 5xx means the website has a problem, not that the licence is bad: treat it like being offline.
            if ((int)response.StatusCode >= 500)
                return FromCache(license, fingerprint);

            // The server confirms the tier too; a file edited to claim "commercial" fails the signature.
            bool valid = answer?.Valid == true;
            if (valid && answer!.Tier is { } tier)
                license.Tier = tier;
            SaveCache(new CacheEntry(fingerprint, valid, DateTime.UtcNow));
            return new LicenseStatus(valid ? LicenseState.Valid : LicenseState.Invalid, license);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            return FromCache(license, fingerprint);
        }
    }

    private LicenseStatus FromCache(LicenseFile license, string fingerprint)
    {
        CacheEntry? cached = null;
        try
        {
            cached = Json.ReadFile<CacheEntry>(cachePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // treated as no cache
        }

        bool fresh = cached is not null && cached.Fingerprint == fingerprint && cached.Valid
            && DateTime.UtcNow - cached.CheckedAtUtc < TimeSpan.FromDays(Math.Max(0, offlineGraceDays));
        return new LicenseStatus(fresh ? LicenseState.ValidOffline : LicenseState.Unverified, license);
    }

    private void SaveCache(CacheEntry entry)
    {
        try
        {
            Json.WriteFileAtomic(cachePath, entry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only costs an offline grace period.
        }
    }

    private sealed record VerifyRequest(
        [property: JsonPropertyName("licenseId")] string LicenseId,
        [property: JsonPropertyName("product")] string Product,
        [property: JsonPropertyName("licensee")] string Licensee,
        [property: JsonPropertyName("issuedAt")] string IssuedAt,
        [property: JsonPropertyName("terms")] string Terms,
        [property: JsonPropertyName("signature")] string Signature,
        [property: JsonPropertyName("tier"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Tier)
    {
        public VerifyRequest(LicenseFile file) : this(file.LicenseId, file.Product, file.Licensee, file.IssuedAt, file.Terms, file.Signature, file.Tier) { }
    }

    private sealed record VerifyResponse([property: JsonPropertyName("valid")] bool Valid, [property: JsonPropertyName("tier")] string? Tier);

    internal sealed record CacheEntry(string Fingerprint, bool Valid, DateTime CheckedAtUtc);
}
