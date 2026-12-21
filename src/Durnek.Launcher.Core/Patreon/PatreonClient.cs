// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Durnek.Launcher.Core.Configuration;

namespace Durnek.Launcher.Core.Patreon;

/// <summary>A download token for Patreon-gated channels.</summary>
public sealed record PatreonAccess(string Token, IReadOnlyList<string> Channels, string Patron);

/// <summary>What happened when the launcher asked for a token.</summary>
public enum PatreonTokenState
{
    /// <summary>Got a token.</summary>
    Ok,
    /// <summary>The login or the pledge ended: log in again (installed files keep working).</summary>
    Ended,
    /// <summary>The site could not be reached; try again later.</summary>
    Offline,
}

/// <summary>
/// Patreon login through the Durnek site. <see cref="LoginAsync"/> opens the browser, the player
/// approves on Patreon, and the site sends the browser back to a one-time local address
/// (http://127.0.0.1:&lt;port&gt;/patreon) with a session id. <see cref="GetAccessAsync"/> trades the
/// session for a short-lived download token, re-checked against Patreon by the site.
/// </summary>
public sealed class PatreonClient(PatreonSettings settings, HttpClient http)
{
    private readonly Uri _site = new(settings.Site.TrimEnd('/') + "/");

    /// <summary>Opens the browser and waits (up to 5 minutes) for the player to finish. Returns the session id, or null.</summary>
    public async Task<string?> LoginAsync(CancellationToken cancellationToken)
    {
        int port = FreePort();
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        using HttpListener listener = new();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        Uri login = new(_site, $"api/patreon/login?project={Uri.EscapeDataString(settings.Project)}&port={port}&nonce={nonce}");
        Process.Start(new ProcessStartInfo(login.ToString()) { UseShellExecute = true });

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        using CancellationTokenRegistration stop = timeout.Token.Register(listener.Stop);
        while (!timeout.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return null;
            }

            string? session = context.Request.Url?.AbsolutePath == "/patreon" ? context.Request.QueryString["session"] : null;
            bool ok = session is { Length: 64 } && session.All(Uri.IsHexDigit) && context.Request.QueryString["nonce"] == nonce;
            await RespondAsync(context, ok
                ? "You're logged in with Patreon. You can close this tab and go back to the launcher."
                : "This login didn't come from your launcher. Please try again from the launcher.").ConfigureAwait(false);
            if (ok)
                return session;
        }
        return null;
    }

    /// <summary>Trades a session for a download token.</summary>
    public async Task<(PatreonTokenState State, PatreonAccess? Access, string? Message)> GetAccessAsync(string session, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await http.PostAsJsonAsync(new Uri(_site, "api/patreon/token"),
                new TokenRequest(settings.Project, session), cancellationToken).ConfigureAwait(false);
            TokenResponse? body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode && body?.Token is { Length: > 0 })
                return (PatreonTokenState.Ok, new PatreonAccess(body.Token, body.Channels ?? [], body.Patron ?? ""), null);
            if (body?.Ended == true || response.StatusCode == HttpStatusCode.Forbidden)
                return (PatreonTokenState.Ended, null, body?.Error);
            return (PatreonTokenState.Offline, null, body?.Error);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            return (PatreonTokenState.Offline, null, null);
        }
    }

    private static int FreePort()
    {
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static async Task RespondAsync(HttpListenerContext context, string message)
    {
        byte[] html = System.Text.Encoding.UTF8.GetBytes(
            "<!doctype html><meta charset=\"utf-8\"><title>Launcher</title><body style=\"font:16px system-ui;background:#0B0D10;color:#E2E8F0;display:grid;place-items:center;min-height:100vh\"><p>"
            + WebUtility.HtmlEncode(message) + "</p>");
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = html.Length;
        await context.Response.OutputStream.WriteAsync(html).ConfigureAwait(false);
        context.Response.Close();
    }

    private sealed record TokenRequest([property: JsonPropertyName("project")] string Project, [property: JsonPropertyName("session")] string Session);

    private sealed class TokenResponse
    {
        [JsonPropertyName("token")] public string? Token { get; set; }
        [JsonPropertyName("channels")] public List<string>? Channels { get; set; }
        [JsonPropertyName("patron")] public string? Patron { get; set; }
        [JsonPropertyName("ended")] public bool? Ended { get; set; }
        [JsonPropertyName("error")] public string? Error { get; set; }
    }
}

/// <summary>
/// Adds the Patreon download token to requests for one host only (the Durnek Hosting site), so the
/// token is never sent anywhere else, even if a manifest points somewhere else.
/// </summary>
public sealed class BearerForHostHandler(string host, string token, HttpMessageHandler? inner = null) : DelegatingHandler(inner ?? new HttpClientHandler())
{
    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // HTTPS to the hosting site only (plain http is allowed for 127.0.0.1, for local testing).
        if (request.RequestUri is { } uri && string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return base.SendAsync(request, cancellationToken);
    }
}
