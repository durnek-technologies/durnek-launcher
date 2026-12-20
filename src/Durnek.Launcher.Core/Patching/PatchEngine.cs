// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Patching;

/// <summary>Settings for one <see cref="PatchEngine"/>.</summary>
public sealed class PatchEngineOptions
{
    /// <summary>Folder the app is installed in.</summary>
    public required string InstallDirectory { get; init; }
    /// <summary>Manifest location (https, http, file URL or folder path).</summary>
    public required string ManifestUrl { get; init; }
    /// <summary>Base64 ECDSA P-256 public key. When set, the manifest must carry a valid signature.</summary>
    public string? PublicKey { get; init; }
    /// <summary>Refuse to run without a public key.</summary>
    public bool RequireSignature { get; init; }
    /// <summary>Relative paths that are never written or removed.</summary>
    public IReadOnlyList<string> ProtectedPaths { get; init; } = [];
    /// <summary>When any file fails, leave every file as it was.</summary>
    public bool RollbackOnFailure { get; init; } = true;
    /// <summary>Concurrent chunk downloads.</summary>
    public int MaxParallelDownloads { get; init; } = 6;
    /// <summary>Full path of the running launcher; its manifest entry is handled by <see cref="SelfUpdater"/>.</summary>
    public string? SelfPath { get; init; } = Environment.ProcessPath;
    /// <summary>Download source; defaults to HTTP/file access.</summary>
    public IPatchSource Source { get; init; } = new PatchSource();
}

/// <summary>What the engine is doing, for progress reports.</summary>
public enum PatchStage
{
    /// <summary>Downloading and checking the manifest.</summary>
    FetchingManifest,
    /// <summary>Comparing local files with the manifest.</summary>
    Checking,
    /// <summary>Downloading chunks and files.</summary>
    Downloading,
    /// <summary>Building and moving files into place.</summary>
    Applying,
    /// <summary>Removing files that left the release.</summary>
    CleaningUp,
}

/// <summary>A progress report. Raised from worker threads.</summary>
/// <param name="Stage">Current step.</param>
/// <param name="Message">Text for the status line.</param>
/// <param name="Fraction">Overall progress of the step, 0-1.</param>
/// <param name="BytesDone">Bytes downloaded so far.</param>
/// <param name="BytesTotal">Bytes to download in total.</param>
/// <param name="Remaining">Estimated time left, when known.</param>
public sealed record PatchProgress(PatchStage Stage, string Message, double Fraction, long BytesDone = 0, long BytesTotal = 0, TimeSpan? Remaining = null);

/// <summary>A problem the user should read. The message is written for people, not developers.</summary>
public sealed class PatchException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>What one file needs.</summary>
public sealed class FilePlan
{
    /// <summary>The file in the new release.</summary>
    public required ManifestFile File { get; init; }
    /// <summary>Full local path.</summary>
    public required string LocalPath { get; init; }
    /// <summary>Chunks that have to be downloaded (empty for whole-file downloads).</summary>
    public List<ManifestChunk> MissingChunks { get; } = [];
    /// <summary>Bytes this file adds to the download.</summary>
    public long DownloadBytes { get; set; }
}

/// <summary>The result of <see cref="PatchEngine.PlanAsync"/>: what an update would do.</summary>
public sealed class PatchPlan
{
    /// <summary>The release being installed.</summary>
    public required PatchManifest Manifest { get; init; }
    /// <summary>Files that need work.</summary>
    public required IReadOnlyList<FilePlan> Files { get; init; }
    /// <summary>Manifest entry of the running launcher when it differs from the published one.</summary>
    public ManifestFile? SelfUpdate { get; init; }
    /// <summary>Total bytes to download (chunks counted once).</summary>
    public long DownloadBytes { get; init; }
    /// <summary>Files that left the release and will be removed.</summary>
    public IReadOnlyList<string> ObsoleteFiles { get; init; } = [];
    /// <summary>Manifest paths that were skipped because they are protected.</summary>
    public IReadOnlyList<string> SkippedProtected { get; init; } = [];
    /// <summary>True when nothing has to be downloaded or changed.</summary>
    public bool IsUpToDate => Files.Count == 0 && ObsoleteFiles.Count == 0;
}

/// <summary>The outcome of <see cref="PatchEngine.ApplyAsync"/>.</summary>
/// <param name="Success">Every file is now exactly as the manifest describes.</param>
/// <param name="Message">Text for the status line.</param>
/// <param name="FailedFiles">Paths that could not be updated.</param>
/// <param name="RolledBack">The install was left as it was before the update.</param>
public sealed record PatchResult(bool Success, string Message, IReadOnlyList<string> FailedFiles, bool RolledBack);

/// <summary>
/// Brings an install folder to the state a manifest describes.
/// <para>How an update works:</para>
/// <list type="number">
/// <item><b>Fetch</b> the manifest (and its signature, when signing is on) and check it.</item>
/// <item><b>Plan</b>: compare every local file with the manifest. Files that did not change since they
/// were last verified are trusted; others are hashed. For a changed chunked file, chunks the user
/// already has - in the old version of the file, or anywhere else in the install - are reused, and
/// only the missing ones are downloaded.</item>
/// <item><b>Download</b> missing chunks in parallel into <c>.durnek/cache</c>, each checked against its SHA-256.</item>
/// <item><b>Build</b> each new file next to the old one as <c>name.durnek-tmp</c>, and check its SHA-256.</item>
/// <item><b>Commit</b>: only when every file was built (or when rollback is off), old files are moved to
/// <c>.durnek/rollback</c> and the new ones moved into place. If a move fails, everything is put back.</item>
/// <item><b>Clean up</b> files that left the release, the cache and the rollback copies, and save the state.</item>
/// </list>
/// Nothing that fails a hash check is ever moved into place.
/// </summary>
public sealed class PatchEngine
{
    private const string TempSuffix = ".durnek-tmp";
    private const int CopyBufferSize = 1024 * 1024;

    private readonly PatchEngineOptions _options;
    private readonly string _dataDirectory;
    private readonly string _statePath;
    private readonly string _cacheDirectory;
    private readonly string _rollbackDirectory;
    private readonly Uri _manifestUri;
    private PatchState _state;
    private PatchManifest? _manifest;
    private Uri? _fileBase;
    private Uri? _chunkBase;

    /// <summary>Raised with progress reports, from worker threads.</summary>
    public event Action<PatchProgress>? Progress;

    /// <summary>Creates an engine for one install folder and manifest.</summary>
    public PatchEngine(PatchEngineOptions options)
    {
        _options = options;
        _dataDirectory = Path.Combine(options.InstallDirectory, SafePath.DataFolderName);
        _statePath = Path.Combine(_dataDirectory, "state.json");
        _cacheDirectory = Path.Combine(_dataDirectory, "cache");
        _rollbackDirectory = Path.Combine(_dataDirectory, "rollback");
        _manifestUri = PatchSource.ToUri(options.ManifestUrl);
        _state = PatchState.Load(_statePath);
    }

    /// <summary>The manifest from the last <see cref="LoadManifestAsync"/>.</summary>
    public PatchManifest? Manifest => _manifest;

    /// <summary>The installed release, from the state file.</summary>
    public PatchState InstalledState => _state;

    #region Manifest

    /// <summary>
    /// Downloads and checks the manifest. Throws <see cref="PatchException"/> with a readable message
    /// when it cannot be used.
    /// </summary>
    public async Task<PatchManifest> LoadManifestAsync(CancellationToken cancellationToken = default)
    {
        Report(new PatchProgress(PatchStage.FetchingManifest, "Checking for updates...", 0));

        bool signed = !string.IsNullOrWhiteSpace(_options.PublicKey);
        if (_options.RequireSignature && !signed)
            throw new PatchException("Updates must be signed, but no public key is configured. Please contact the publisher.");

        byte[] bytes = [];
        bool signatureOk = !signed;
        try
        {
            // The manifest and its signature are uploaded one after the other, so a mismatch can be an
            // upload in progress: try again a couple of times before giving up.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0)
                    await Task.Delay(2000, cancellationToken).ConfigureAwait(false);

                bytes = await _options.Source.GetBytesAsync(_manifestUri, noCache: true, cancellationToken).ConfigureAwait(false);
                if (!signed)
                    break;

                Uri signatureUri = new(_manifestUri + ManifestSignature.Suffix);
                string signature;
                try
                {
                    signature = Encoding.UTF8.GetString(await _options.Source.GetBytesAsync(signatureUri, noCache: true, cancellationToken).ConfigureAwait(false));
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    continue;
                }

                signatureOk = ManifestSignature.Verify(bytes, signature, _options.PublicKey!);
                if (signatureOk)
                    break;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new PatchException("The update server can't be reached right now. Check your connection and try again.", ex);
        }

        if (!signatureOk)
            throw new PatchException("The update could not be verified (its signature does not match). It was not installed.");

        ManifestParser.Result parsed = ManifestParser.Parse(bytes);
        if (!parsed.IsValid)
            throw new PatchException("The update information from the server is not valid: " + string.Join(" ", parsed.Errors.Take(3)));

        PatchManifest manifest = parsed.Manifest!;

        // Never go back to an older release from the same source (a stale CDN copy, or a replay).
        bool sameSource = string.Equals(_state.ManifestUrl, _options.ManifestUrl, StringComparison.OrdinalIgnoreCase);
        if (sameSource && manifest.Release < _state.Release)
            throw new PatchException("The server offers an older version than the one installed. Please try again later.");

        _manifest = manifest;
        _fileBase = new Uri(_manifestUri, WithTrailingSlash(manifest.FileBaseUrl ?? "files/"));
        _chunkBase = new Uri(_manifestUri, WithTrailingSlash(manifest.ChunkBaseUrl ?? "chunks/"));
        return manifest;
    }

    #endregion

    #region Planning

    /// <summary>
    /// Works out what has to change. <paramref name="fullCheck"/> (Repair) hashes every file instead of
    /// trusting files that were verified before.
    /// </summary>
    public async Task<PatchPlan> PlanAsync(bool fullCheck, CancellationToken cancellationToken = default)
    {
        PatchManifest manifest = _manifest ?? throw new InvalidOperationException("Call LoadManifestAsync first.");
        return await Task.Run(() => Plan(manifest, fullCheck, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    private PatchPlan Plan(PatchManifest manifest, bool fullCheck, CancellationToken cancellationToken)
    {
        List<FilePlan> plans = [];
        List<string> skipped = [];
        ManifestFile? selfUpdate = null;
        string selfPath = _options.SelfPath is null ? "" : Path.GetFullPath(_options.SelfPath);
        Dictionary<string, ChunkLocation>? oldChunks = null;
        HashSet<string> plannedChunks = new(StringComparer.Ordinal);
        long downloadBytes = 0;
        int index = 0;

        foreach (ManifestFile file in manifest.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            Report(new PatchProgress(PatchStage.Checking, $"Checking {file.Path}", (double)index / Math.Max(1, manifest.Files.Count)));

            if (SafePath.IsProtected(file.Path, _options.ProtectedPaths))
            {
                skipped.Add(file.Path);
                continue;
            }

            string localPath = SafePath.Combine(_options.InstallDirectory, file.Path);

            // The running launcher cannot overwrite itself; SelfUpdater handles it.
            if (selfPath.Length > 0 && string.Equals(localPath, selfPath, StringComparison.OrdinalIgnoreCase))
            {
                if (!File.Exists(localPath) || Hashing.Sha256File(localPath) != file.Sha256)
                    selfUpdate = file;
                continue;
            }

            FileInfo info = new(localPath);
            _state.Files.TryGetValue(file.Path, out InstalledFile? known);

            if (info.Exists && info.Length == file.SizeBytes)
            {
                if (!fullCheck && known is not null && known.Sha256 == file.Sha256 && known.MatchesDisk(info))
                    continue;

                if (Hashing.Sha256File(localPath) == file.Sha256)
                {
                    Remember(file, info);
                    continue;
                }
            }

            FilePlan plan = new() { File = file, LocalPath = localPath };
            if (file.IsChunked)
            {
                oldChunks ??= IndexInstalledChunks();

                // Chunks of the new layout that already sit at the same place in the local file
                // (common for files that were only changed near the end, or a damaged file).
                bool trustOldLayout = known is { Chunks: not null } && known.MatchesDisk(info);
                Dictionary<string, ChunkLocation> inPlace = info.Exists && !trustOldLayout
                    ? FindChunksInPlace(localPath, file.Chunks!)
                    : [];

                foreach (ManifestChunk chunk in file.Chunks!)
                {
                    if (inPlace.ContainsKey(chunk.Sha256) || oldChunks.ContainsKey(chunk.Sha256))
                        continue;
                    if (!plannedChunks.Add(chunk.Sha256))
                        continue; // already counted for another file

                    plan.MissingChunks.Add(chunk);
                    plan.DownloadBytes += chunk.SizeBytes;
                }

                foreach ((string hash, ChunkLocation location) in inPlace)
                    oldChunks.TryAdd(hash, location);
            }
            else
            {
                plan.DownloadBytes = file.SizeBytes;
            }

            downloadBytes += plan.DownloadBytes;
            plans.Add(plan);
        }

        // Files the launcher installed before that are not part of this release any more.
        HashSet<string> current = new(manifest.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        List<string> obsolete = _state.Files.Keys
            .Where(path => !current.Contains(path) && SafePath.IsSafeRelativePath(path) && !SafePath.IsProtected(path, _options.ProtectedPaths))
            .Where(path => File.Exists(SafePath.Combine(_options.InstallDirectory, path)))
            .ToList();

        SaveState();
        return new PatchPlan
        {
            Manifest = manifest,
            Files = plans,
            SelfUpdate = selfUpdate,
            DownloadBytes = downloadBytes,
            ObsoleteFiles = obsolete,
            SkippedProtected = skipped,
        };
    }

    // Every chunk of every installed file that is still unchanged on disk, by hash.
    // Where a chunk is found is only a hint: its bytes are hashed again before they are used.
    private Dictionary<string, ChunkLocation> IndexInstalledChunks()
    {
        Dictionary<string, ChunkLocation> index = new(StringComparer.Ordinal);
        foreach ((string path, InstalledFile installed) in _state.Files)
        {
            if (installed.Chunks is null || !SafePath.IsSafeRelativePath(path))
                continue;

            string localPath = SafePath.Combine(_options.InstallDirectory, path);
            if (!installed.MatchesDisk(new FileInfo(localPath)))
                continue;

            long offset = 0;
            foreach (ManifestChunk chunk in installed.Chunks)
            {
                index.TryAdd(chunk.Sha256, new ChunkLocation(localPath, offset, chunk.SizeBytes));
                offset += chunk.SizeBytes;
            }
        }
        return index;
    }

    private static Dictionary<string, ChunkLocation> FindChunksInPlace(string localPath, List<ManifestChunk> chunks)
    {
        Dictionary<string, ChunkLocation> found = new(StringComparer.Ordinal);
        try
        {
            using FileStream stream = new(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferSize, FileOptions.SequentialScan);
            long offset = 0;
            byte[] buffer = [];
            foreach (ManifestChunk chunk in chunks)
            {
                if (offset + chunk.SizeBytes > stream.Length)
                    break;

                if (buffer.Length < chunk.SizeBytes)
                    buffer = new byte[chunk.SizeBytes];
                stream.Position = offset;
                stream.ReadExactly(buffer, 0, (int)chunk.SizeBytes);
                if (Hashing.Sha256Hex(buffer.AsSpan(0, (int)chunk.SizeBytes)) == chunk.Sha256)
                    found.TryAdd(chunk.Sha256, new ChunkLocation(localPath, offset, chunk.SizeBytes));

                offset += chunk.SizeBytes;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An unreadable file simply has nothing to reuse.
        }
        return found;
    }

    #endregion

    #region Apply

    /// <summary>
    /// Downloads and installs everything in <paramref name="plan"/>. Never throws for download or
    /// disk problems: the result says what happened.
    /// </summary>
    public async Task<PatchResult> ApplyAsync(PatchPlan plan, CancellationToken cancellationToken = default)
    {
        if (_manifest is null || !ReferenceEquals(plan.Manifest, _manifest))
            throw new InvalidOperationException("The plan does not belong to the loaded manifest.");

        try
        {
            CheckDiskSpace(plan);
            ByteProgress progress = new(plan.DownloadBytes, this);

            // 1. Download every missing chunk once, in parallel.
            await DownloadChunksAsync(plan.Files.SelectMany(f => f.MissingChunks), progress, cancellationToken).ConfigureAwait(false);

            // 2. Build every new file next to the old one and check it.
            List<FilePlan> built = [];
            List<string> failed = [];
            int number = 0;
            foreach (FilePlan file in plan.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                number++;
                Report(new PatchProgress(PatchStage.Applying, $"Preparing {file.File.Path} ({number}/{plan.Files.Count})", progress.Fraction, progress.Done, progress.Total));

                string tempPath = file.LocalPath + TempSuffix;
                if (await BuildFileAsync(file.File, tempPath, progress, cancellationToken).ConfigureAwait(false))
                    built.Add(file);
                else
                    failed.Add(file.File.Path);
            }

            if (failed.Count > 0 && _options.RollbackOnFailure)
            {
                foreach (FilePlan file in built)
                    TryDelete(file.LocalPath + TempSuffix);
                return new PatchResult(false, FailureMessage(failed), failed, RolledBack: true);
            }

            // 3. Move the new files into place, keeping the old ones until the end.
            List<(string Target, string? Backup)> committed = [];
            try
            {
                foreach (FilePlan file in built)
                {
                    committed.Add(Commit(file.LocalPath));
                    Remember(file.File, new FileInfo(file.LocalPath));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                RestoreBackups(committed);
                foreach (FilePlan file in built)
                    TryDelete(file.LocalPath + TempSuffix);
                SaveState();
                return new PatchResult(false, "A file is in use and could not be replaced. Close the app and try again.", built.Select(f => f.File.Path).ToList(), RolledBack: true);
            }

            if (failed.Count > 0)
            {
                // Rollback is off: keep what worked, so the next try downloads less.
                SaveState();
                return new PatchResult(false, FailureMessage(failed), failed, RolledBack: false);
            }

            // 4. Clean up.
            Report(new PatchProgress(PatchStage.CleaningUp, "Finishing up...", 1, progress.Done, progress.Total));
            foreach (string path in plan.ObsoleteFiles)
            {
                string localPath = SafePath.Combine(_options.InstallDirectory, path);
                try
                {
                    File.SetAttributes(localPath, FileAttributes.Normal);
                    File.Delete(localPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // An old file that is still in use is tried again next time.
                    continue;
                }
                _state.Files.Remove(path);
            }

            _state.Release = _manifest.Release;
            _state.Version = _manifest.Version;
            _state.ManifestUrl = _options.ManifestUrl;
            SaveState();
            TryDeleteDirectory(_rollbackDirectory);
            TryDeleteDirectory(_cacheDirectory);

            return new PatchResult(true, "You are up to date.", [], RolledBack: false);
        }
        catch (OperationCanceledException)
        {
            foreach (FilePlan file in plan.Files)
                TryDelete(file.LocalPath + TempSuffix);
            return new PatchResult(false, "The update was cancelled. Nothing was changed.", [], RolledBack: true);
        }
        catch (PatchException ex)
        {
            return new PatchResult(false, ex.Message, [], RolledBack: true);
        }
    }

    /// <summary>
    /// Builds one manifest file at <paramref name="targetPath"/> (from chunks or as a whole download)
    /// and checks its SHA-256. Used for normal files and by <see cref="SelfUpdater"/>.
    /// Returns false, and removes the target, when the result does not match.
    /// </summary>
    public async Task<bool> BuildFileAsync(ManifestFile file, string targetPath, ByteProgress? progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        try
        {
            bool ok = file.IsChunked
                ? await AssembleFromChunksAsync(file, targetPath, progress, cancellationToken).ConfigureAwait(false)
                : await DownloadWholeFileAsync(file, targetPath, progress, cancellationToken).ConfigureAwait(false);
            if (!ok)
                TryDelete(targetPath);
            return ok;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            Report(new PatchProgress(PatchStage.Applying, $"{file.Path} could not be updated: {ex.Message}", progress?.Fraction ?? 0));
            TryDelete(targetPath);
            return false;
        }
    }

    private async Task<bool> AssembleFromChunksAsync(ManifestFile file, string targetPath, ByteProgress? progress, CancellationToken cancellationToken)
    {
        Dictionary<string, ChunkLocation> local = IndexInstalledChunks();
        string currentPath = SafePath.Combine(_options.InstallDirectory, file.Path);
        if (File.Exists(currentPath))
        {
            foreach ((string hash, ChunkLocation location) in FindChunksInPlace(currentPath, file.Chunks!))
                local.TryAdd(hash, location);
        }

        using IncrementalHash fileHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (FileStream output = new(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, CopyBufferSize, FileOptions.Asynchronous))
        {
            foreach (ManifestChunk chunk in file.Chunks!)
            {
                cancellationToken.ThrowIfCancellationRequested();

                byte[]? data = null;
                if (local.TryGetValue(chunk.Sha256, out ChunkLocation location))
                    data = await TryReadLocalChunkAsync(location, chunk, cancellationToken).ConfigureAwait(false);

                // Not available locally (or no longer matching): use the cache, downloading when needed.
                data ??= await ReadCachedChunkAsync(chunk, progress, cancellationToken).ConfigureAwait(false);
                if (data is null)
                    return false;

                await output.WriteAsync(data, cancellationToken).ConfigureAwait(false);
                fileHash.AppendData(data);
            }
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            if (output.Length != file.SizeBytes)
                return false;
        }

        return Hashing.ToHex(fileHash.GetHashAndReset()) == file.Sha256;
    }

    private async Task<bool> DownloadWholeFileAsync(ManifestFile file, string targetPath, ByteProgress? progress, CancellationToken cancellationToken)
    {
        // The hash in the query string makes CDNs treat every version as a new object.
        Uri uri = new(_fileBase!, EscapePath(file.Path) + (_fileBase!.IsFile ? "" : "?v=" + file.Sha256[..16]));

        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long written = 0;
        await using (Stream input = await _options.Source.OpenReadAsync(uri, cancellationToken).ConfigureAwait(false))
        await using (FileStream output = new(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, CopyBufferSize, FileOptions.Asynchronous))
        {
            byte[] buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                written += read;
                if (written > file.SizeBytes)
                    return false; // more data than announced: stop early
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                progress?.Add(read, $"Downloading {file.Path}");
            }
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        return written == file.SizeBytes && Hashing.ToHex(hash.GetHashAndReset()) == file.Sha256;
    }

    private async Task DownloadChunksAsync(IEnumerable<ManifestChunk> chunks, ByteProgress progress, CancellationToken cancellationToken)
    {
        List<ManifestChunk> list = chunks.DistinctBy(c => c.Sha256).ToList();
        if (list.Count == 0)
            return;

        await Parallel.ForEachAsync(list, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(_options.MaxParallelDownloads, 1, 16), CancellationToken = cancellationToken },
            async (chunk, token) =>
            {
                // A chunk that fails here is retried while its file is built; failures surface there.
                await ReadCachedChunkAsync(chunk, progress, token).ConfigureAwait(false);
            }).ConfigureAwait(false);
    }

    // Returns the chunk's bytes from the cache, downloading (and checking) it when it is not there.
    private async Task<byte[]?> ReadCachedChunkAsync(ManifestChunk chunk, ByteProgress? progress, CancellationToken cancellationToken)
    {
        string cachePath = Path.Combine(_cacheDirectory, chunk.Sha256[..2], chunk.Sha256);
        if (File.Exists(cachePath))
        {
            byte[] cached = await File.ReadAllBytesAsync(cachePath, cancellationToken).ConfigureAwait(false);
            if (cached.LongLength == chunk.SizeBytes && Hashing.Sha256Hex(cached) == chunk.Sha256)
                return cached;
            TryDelete(cachePath);
        }

        Uri uri = new(_chunkBase!, $"{chunk.Sha256[..2]}/{chunk.Sha256}");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                byte[] data = await _options.Source.GetBytesAsync(uri, noCache: false, cancellationToken).ConfigureAwait(false);
                if (data.LongLength == chunk.SizeBytes && Hashing.Sha256Hex(data) == chunk.Sha256)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
                    await File.WriteAllBytesAsync(cachePath, data, cancellationToken).ConfigureAwait(false);
                    progress?.Add(data.LongLength, "Downloading update");
                    return data;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                // try again below
            }

            await Task.Delay(500 * (attempt + 1), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    private static async Task<byte[]?> TryReadLocalChunkAsync(ChunkLocation location, ManifestChunk chunk, CancellationToken cancellationToken)
    {
        try
        {
            await using FileStream stream = new(location.Path, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferSize, FileOptions.Asynchronous);
            if (location.Offset + chunk.SizeBytes > stream.Length)
                return null;

            byte[] data = new byte[chunk.SizeBytes];
            stream.Position = location.Offset;
            await stream.ReadExactlyAsync(data, cancellationToken).ConfigureAwait(false);
            return Hashing.Sha256Hex(data) == chunk.Sha256 ? data : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Moves the built file over the target, keeping the old one in the rollback folder.
    private (string Target, string? Backup) Commit(string target)
    {
        string temp = target + TempSuffix;
        string? backup = null;
        if (File.Exists(target))
        {
            string relative = Path.GetRelativePath(_options.InstallDirectory, target);
            backup = Path.Combine(_rollbackDirectory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
            File.SetAttributes(target, FileAttributes.Normal);
            File.Move(target, backup, overwrite: true);
        }

        try
        {
            File.Move(temp, target, overwrite: true);
        }
        catch
        {
            if (backup is not null)
                File.Move(backup, target, overwrite: true);
            throw;
        }
        return (target, backup);
    }

    private static void RestoreBackups(List<(string Target, string? Backup)> committed)
    {
        for (int i = committed.Count - 1; i >= 0; i--)
        {
            (string target, string? backup) = committed[i];
            try
            {
                if (backup is not null)
                    File.Move(backup, target, overwrite: true);
                else
                    TryDelete(target);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Could not restore {target}: {ex.Message}");
            }
        }
    }

    private void CheckDiskSpace(PatchPlan plan)
    {
        long needed = plan.Files.Sum(f => f.File.SizeBytes) + plan.DownloadBytes + 64L * 1024 * 1024;
        try
        {
            DriveInfo drive = new(Path.GetPathRoot(Path.GetFullPath(_options.InstallDirectory))!);
            if (drive.IsReady && drive.AvailableFreeSpace < needed)
                throw new PatchException($"Not enough free disk space. This update needs {ByteFormat.Size(needed)}.");
        }
        catch (ArgumentException)
        {
            // Network paths have no drive information; just try.
        }
    }

    private static string FailureMessage(List<string> failed) => failed.Count == 1
        ? $"{failed[0]} could not be updated. Press Repair to try again."
        : $"{failed.Count} files could not be updated. Press Repair to try again.";

    #endregion

    #region Helpers

    private void Remember(ManifestFile file, FileInfo info)
    {
        info.Refresh();
        lock (_state)
        {
            _state.Files[file.Path] = new InstalledFile
            {
                SizeBytes = info.Length,
                WriteTimeTicks = info.LastWriteTimeUtc.Ticks,
                Sha256 = file.Sha256,
                Chunks = file.Chunks,
            };
        }
    }

    private void SaveState()
    {
        try
        {
            lock (_state)
                _state.Save(_statePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without a state file the next start hashes everything once; not worth failing over.
        }
    }

    internal void Report(PatchProgress progress) => Progress?.Invoke(progress);

    private static string WithTrailingSlash(string url) => url.EndsWith('/') ? url : url + "/";

    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the next run.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the next run.
        }
    }

    private readonly record struct ChunkLocation(string Path, long Offset, long Size);

    #endregion

    /// <summary>Counts downloaded bytes and turns them into throttled progress reports with an ETA.</summary>
    public sealed class ByteProgress
    {
        private readonly PatchEngine _engine;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _done;
        private long _lastReport;

        internal ByteProgress(long total, PatchEngine engine)
        {
            Total = total;
            _engine = engine;
        }

        /// <summary>Bytes expected.</summary>
        public long Total { get; private set; }
        /// <summary>Bytes received so far.</summary>
        public long Done => Interlocked.Read(ref _done);
        /// <summary>0-1.</summary>
        public double Fraction => Total <= 0 ? 1 : Math.Min(1, (double)Done / Total);

        internal void Add(long bytes, string message)
        {
            long done = Interlocked.Add(ref _done, bytes);
            if (done > Total)
                Total = done; // a chunk that had to be fetched again

            // A few reports per second are plenty.
            long now = _clock.ElapsedMilliseconds;
            long last = Interlocked.Read(ref _lastReport);
            if (now - last < 100 && done < Total)
                return;
            Interlocked.Exchange(ref _lastReport, now);

            TimeSpan? remaining = null;
            double seconds = _clock.Elapsed.TotalSeconds;
            if (seconds > 2 && done > 0)
                remaining = TimeSpan.FromSeconds((Total - done) / (done / seconds));

            _engine.Report(new PatchProgress(PatchStage.Downloading, $"{message} - {ByteFormat.Size(done)} of {ByteFormat.Size(Total)}", Fraction, done, Total, remaining));
        }
    }
}
