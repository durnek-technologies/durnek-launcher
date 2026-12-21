// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Net.Http.Headers;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// Where releases are downloaded from. <see cref="PatchSource"/> handles http(s) and local
/// folders; tests can substitute their own implementation.
/// </summary>
public interface IPatchSource
{
    /// <summary>Downloads a small file completely. <paramref name="noCache"/> asks CDNs for a fresh copy.</summary>
    Task<byte[]> GetBytesAsync(Uri uri, bool noCache, CancellationToken cancellationToken);

    /// <summary>Opens a large file for streaming.</summary>
    Task<Stream> OpenReadAsync(Uri uri, CancellationToken cancellationToken);
}

/// <summary>
/// Downloads over HTTP(S) or reads from disk (<c>file://</c> URLs), so a release can be tested
/// from a local folder before it is uploaded to a CDN (a content delivery network such as
/// Cloudflare R2, Amazon S3 or any web server).
/// </summary>
public sealed class PatchSource : IPatchSource
{
    private static readonly HttpClient s_sharedClient = CreateClient();
    private readonly HttpClient _client;

    /// <summary>Uses a shared <see cref="HttpClient"/> unless one is passed in.</summary>
    public PatchSource(HttpClient? client = null) => _client = client ?? s_sharedClient;

    /// <inheritdoc />
    public async Task<byte[]> GetBytesAsync(Uri uri, bool noCache, CancellationToken cancellationToken)
    {
        if (uri.IsFile)
            return await File.ReadAllBytesAsync(uri.LocalPath, cancellationToken).ConfigureAwait(false);

        using HttpRequestMessage request = new(HttpMethod.Get, uri);
        if (noCache)
        {
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            request.Headers.Pragma.ParseAdd("no-cache");
        }

        using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Stream> OpenReadAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (uri.IsFile)
            return new FileStream(uri.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);

        HttpResponseMessage response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        try
        {
            response.EnsureSuccessStatusCode();
            Stream inner = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return new ResponseStream(inner, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Turns a manifest location into a URI: accepts http(s) and file URLs and plain local paths.
    /// </summary>
    public static Uri ToUri(string location)
    {
        if (Uri.TryCreate(location, UriKind.Absolute, out Uri? uri) && (uri.Scheme is "http" or "https" || uri.IsFile))
            return uri;
        return new Uri(Path.GetFullPath(location));
    }

    private static HttpClient CreateClient()
    {
        HttpClient client = new() { Timeout = TimeSpan.FromMinutes(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DurnekLauncher/1.1");
        return client;
    }

    // Disposes the HTTP response together with its body stream.
    private sealed class ResponseStream(Stream inner, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                response.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
