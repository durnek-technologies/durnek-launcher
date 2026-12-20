// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial

using Durnek.Launcher.Core.Patching;

namespace Durnek.Launcher.Tests;

/// <summary>
/// End-to-end: build releases with <see cref="ReleaseBuilder"/>, then install and update them
/// from a local folder with <see cref="PatchEngine"/>, exactly as the launcher does over HTTP.
/// </summary>
public sealed class PatchEngineTests : IDisposable
{
    private static readonly ChunkerOptions Small = new(1024, 4096, 16384);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "durnek-tests-" + Guid.NewGuid().ToString("N"));
    private string App => Path.Combine(_root, "app");
    private string Server => Path.Combine(_root, "server");
    private string Install => Path.Combine(_root, "install");

    public PatchEngineTests()
    {
        Directory.CreateDirectory(App);
        Directory.CreateDirectory(Install);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private void WriteApp(string relative, byte[] data)
    {
        string path = Path.Combine(App, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
    }

    private void Publish(long release, string? privateKey = null) => ReleaseBuilder.Build(new ReleaseBuildOptions
    {
        InputDirectory = App,
        OutputDirectory = Server,
        Version = $"1.0.{release}",
        Release = release,
        ChunkThresholdBytes = 8 * 1024,
        Chunking = Small,
        PrivateKeyPem = privateKey,
    });

    private PatchEngine Engine(CountingSource? source = null, string? publicKey = null, bool rollback = true) => new(new PatchEngineOptions
    {
        InstallDirectory = Install,
        ManifestUrl = new Uri(Path.Combine(Server, "manifest.json")).AbsoluteUri,
        PublicKey = publicKey,
        RollbackOnFailure = rollback,
        SelfPath = null,
        Source = source ?? new CountingSource(),
    });

    private static async Task<PatchResult> UpdateAsync(PatchEngine engine, bool fullCheck = false)
    {
        await engine.LoadManifestAsync();
        PatchPlan plan = await engine.PlanAsync(fullCheck);
        return await engine.ApplyAsync(plan);
    }

    private static byte[] RandomBytes(int length, int seed)
    {
        byte[] data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    private void AssertInstalledMatchesApp()
    {
        foreach (string file in Directory.EnumerateFiles(App, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(App, file);
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Combine(Install, relative)));
        }
    }

    [Fact]
    public async Task FirstInstall_DownloadsEverythingAndMatches()
    {
        WriteApp("readme.txt", "hello"u8.ToArray());
        WriteApp("Data/world.pak", RandomBytes(200_000, 1));
        Publish(1);

        PatchResult result = await UpdateAsync(Engine());

        Assert.True(result.Success, result.Message);
        AssertInstalledMatchesApp();

        // A second run has nothing to do.
        PatchEngine again = Engine();
        await again.LoadManifestAsync();
        Assert.True((await again.PlanAsync(false)).IsUpToDate);
    }

    [Fact]
    public async Task Update_DownloadsOnlyChangedChunks()
    {
        byte[] world = RandomBytes(400_000, 2);
        WriteApp("Data/world.pak", world);
        Publish(1);
        Assert.True((await UpdateAsync(Engine())).Success);

        // Change a few bytes in the middle of the big file.
        world[200_000] ^= 0xFF;
        world[200_001] ^= 0xFF;
        WriteApp("Data/world.pak", world);
        Publish(2);

        CountingSource source = new();
        PatchEngine engine = Engine(source);
        await engine.LoadManifestAsync();
        PatchPlan plan = await engine.PlanAsync(false);
        Assert.True(plan.DownloadBytes < 40_000, $"planned {plan.DownloadBytes} bytes for a 2-byte change");

        PatchResult result = await engine.ApplyAsync(plan);
        Assert.True(result.Success, result.Message);
        Assert.True(source.ChunkBytes < 40_000, $"downloaded {source.ChunkBytes} bytes");
        AssertInstalledMatchesApp();
        Assert.Equal(2, engine.InstalledState.Release);
    }

    [Fact]
    public async Task Repair_FixesADamagedFile()
    {
        WriteApp("Data/world.pak", RandomBytes(100_000, 3));
        WriteApp("config.ini", "a=1"u8.ToArray());
        Publish(1);
        Assert.True((await UpdateAsync(Engine())).Success);

        // Damage a byte without changing size or write time, so only a full check notices.
        string installed = Path.Combine(Install, "Data", "world.pak");
        DateTime stamp = File.GetLastWriteTimeUtc(installed);
        byte[] bytes = File.ReadAllBytes(installed);
        bytes[50_000] ^= 1;
        File.WriteAllBytes(installed, bytes);
        File.SetLastWriteTimeUtc(installed, stamp);

        PatchEngine quick = Engine();
        await quick.LoadManifestAsync();
        Assert.True((await quick.PlanAsync(false)).IsUpToDate);

        PatchResult repaired = await UpdateAsync(Engine(), fullCheck: true);
        Assert.True(repaired.Success, repaired.Message);
        AssertInstalledMatchesApp();
    }

    [Fact]
    public async Task CorruptChunkOnServer_FailsAndLeavesOldFilesInPlace()
    {
        WriteApp("Data/world.pak", RandomBytes(100_000, 4));
        Publish(1);
        Assert.True((await UpdateAsync(Engine())).Success);
        byte[] v1 = File.ReadAllBytes(Path.Combine(Install, "Data", "world.pak"));

        WriteApp("Data/world.pak", RandomBytes(100_000, 5));
        Publish(2);
        foreach (string chunk in Directory.EnumerateFiles(Path.Combine(Server, "chunks"), "*", SearchOption.AllDirectories))
        {
            byte[] data = File.ReadAllBytes(chunk);
            data[0] ^= 0xFF; // every chunk on the server is now damaged
            File.WriteAllBytes(chunk, data);
        }

        PatchResult result = await UpdateAsync(Engine());

        Assert.False(result.Success);
        Assert.True(result.RolledBack);
        Assert.Equal(v1, File.ReadAllBytes(Path.Combine(Install, "Data", "world.pak")));
        Assert.Empty(Directory.EnumerateFiles(Install, "*.durnek-tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task RemovedFiles_AreCleanedUp_ButUntrackedFilesStay()
    {
        WriteApp("old.dll", "old"u8.ToArray());
        WriteApp("keep.txt", "keep"u8.ToArray());
        Publish(1);
        Assert.True((await UpdateAsync(Engine())).Success);
        File.WriteAllText(Path.Combine(Install, "user-notes.txt"), "mine");

        File.Delete(Path.Combine(App, "old.dll"));
        Publish(2);
        Assert.True((await UpdateAsync(Engine())).Success);

        Assert.False(File.Exists(Path.Combine(Install, "old.dll")));
        Assert.True(File.Exists(Path.Combine(Install, "keep.txt")));
        Assert.True(File.Exists(Path.Combine(Install, "user-notes.txt")));
    }

    [Fact]
    public async Task SignedManifest_IsRequiredWhenAKeyIsSet()
    {
        (string privateKey, string publicKey) = ManifestSignature.CreateKeyPair();
        WriteApp("a.txt", "a"u8.ToArray());

        Publish(1, privateKey);
        Assert.True((await UpdateAsync(Engine(publicKey: publicKey))).Success);

        // An unsigned (or tampered) release is refused.
        WriteApp("a.txt", "b"u8.ToArray());
        Publish(2);
        PatchException error = await Assert.ThrowsAsync<PatchException>(() => Engine(publicKey: publicKey).LoadManifestAsync());
        Assert.Contains("signature", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OlderRelease_IsRefused()
    {
        WriteApp("a.txt", "a"u8.ToArray());
        Publish(5);
        Assert.True((await UpdateAsync(Engine())).Success);

        // Simulate a stale copy of an older manifest on the server.
        string manifestPath = Path.Combine(Server, "manifest.json");
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace("\"release\": 5", "\"release\": 4", StringComparison.Ordinal));

        await Assert.ThrowsAsync<PatchException>(() => Engine().LoadManifestAsync());
    }

    [Fact]
    public async Task ProtectedPaths_AreNeverTouched()
    {
        WriteApp("saves/slot1.dat", "from server"u8.ToArray());
        WriteApp("app.txt", "app"u8.ToArray());
        Publish(1);
        Directory.CreateDirectory(Path.Combine(Install, "saves"));
        File.WriteAllText(Path.Combine(Install, "saves", "slot1.dat"), "my progress");

        PatchEngine engine = new(new PatchEngineOptions
        {
            InstallDirectory = Install,
            ManifestUrl = Path.Combine(Server, "manifest.json"),
            ProtectedPaths = ["saves/"],
            SelfPath = null,
        });
        Assert.True((await UpdateAsync(engine)).Success);
        Assert.Equal("my progress", File.ReadAllText(Path.Combine(Install, "saves", "slot1.dat")));
        Assert.True(File.Exists(Path.Combine(Install, "app.txt")));
    }

    /// <summary>Reads from disk and counts chunk bytes, to prove updates are small.</summary>
    private sealed class CountingSource : IPatchSource
    {
        private readonly PatchSource _inner = new();
        public long ChunkBytes;

        public async Task<byte[]> GetBytesAsync(Uri uri, bool noCache, CancellationToken cancellationToken)
        {
            byte[] data = await _inner.GetBytesAsync(uri, noCache, cancellationToken);
            if (uri.AbsolutePath.Contains("/chunks/", StringComparison.Ordinal))
                Interlocked.Add(ref ChunkBytes, data.LongLength);
            return data;
        }

        public Task<Stream> OpenReadAsync(Uri uri, CancellationToken cancellationToken) => _inner.OpenReadAsync(uri, cancellationToken);
    }
}
