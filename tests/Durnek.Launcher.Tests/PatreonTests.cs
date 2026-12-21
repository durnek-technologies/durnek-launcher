// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial

using Durnek.Launcher.Core.Configuration;
using Durnek.Launcher.Core.Patreon;
using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Tests;

public class PatreonTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        public List<(Uri Uri, string? Auth)> Seen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add((request.RequestUri!, request.Headers.Authorization?.ToString()));
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }

    [Fact]
    public async Task Token_IsOnlySentToTheHostingSite_OverHttps()
    {
        Recorder recorder = new();
        using HttpClient client = new(new BearerForHostHandler("launcher.mydurnek.com", "tok", recorder));

        await client.GetAsync(new Uri("https://launcher.mydurnek.com/r/game/patrons/manifest.json"));
        await client.GetAsync(new Uri("http://launcher.mydurnek.com/r/game/patrons/manifest.json"));
        await client.GetAsync(new Uri("https://cdn.example.com/chunks/ab/ab12"));
        await client.GetAsync(new Uri("https://launcher.mydurnek.com.evil.example/r/x"));

        Assert.Equal("Bearer tok", recorder.Seen[0].Auth);
        Assert.Null(recorder.Seen[1].Auth);
        Assert.Null(recorder.Seen[2].Auth);
        Assert.Null(recorder.Seen[3].Auth);
    }

    [Fact]
    public void Config_ReadsPatreonSettings()
    {
        LauncherConfig config = Json.Deserialize<LauncherConfig>("""{ "manifestUrl": "https://launcher.mydurnek.com/r/game/patrons/manifest.json", "patreon": { "project": "game" } }""")!;
        Assert.Equal("game", config.Patreon!.Project);
        Assert.Equal("https://launcher.mydurnek.com", config.Patreon.Site);

        Assert.Null(Json.Deserialize<LauncherConfig>("{}")!.Patreon);
    }
}
