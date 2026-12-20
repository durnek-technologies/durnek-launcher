// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Net.Sockets;
using Durnek.Launcher.Core.Configuration;

namespace Durnek.Launcher.Core.Status;

/// <summary>
/// Checks whether the servers listed in launcher.json answer. Each check gives up after two
/// seconds, and all of them run at the same time, so a server that is down never slows the launcher.
/// </summary>
public sealed class StatusChecker(HttpClient httpClient)
{
    /// <summary>Runs one check. <paramref name="manifestUrl"/> replaces the "$manifest" target.</summary>
    public async Task<bool> CheckAsync(StatusCheck check, string manifestUrl, CancellationToken cancellationToken = default)
    {
        string target = check.Target == "$manifest" ? manifestUrl : check.Target;
        if (string.IsNullOrWhiteSpace(target))
            return false;

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));

        try
        {
            if (string.Equals(check.Type, "tcp", StringComparison.OrdinalIgnoreCase))
            {
                int colon = target.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(target[(colon + 1)..], out int port))
                    return false;
                using TcpClient client = new();
                await client.ConnectAsync(target[..colon], port, timeout.Token).ConfigureAwait(false);
                return client.Connected;
            }

            if (!Uri.TryCreate(target, UriKind.Absolute, out Uri? uri))
                return false;
            if (uri.IsFile)
                return File.Exists(uri.LocalPath) || Directory.Exists(uri.LocalPath);

            // Some hosts refuse HEAD requests but are up: any answer below 500 counts as online.
            using HttpRequestMessage request = new(HttpMethod.Head, uri);
            using HttpResponseMessage response = await httpClient.SendAsync(request, timeout.Token).ConfigureAwait(false);
            return (int)response.StatusCode < 500;
        }
        catch (Exception ex) when (ex is HttpRequestException or SocketException or OperationCanceledException or IOException)
        {
            return false;
        }
    }
}
