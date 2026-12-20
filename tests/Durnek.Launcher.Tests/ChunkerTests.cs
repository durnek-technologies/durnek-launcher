// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial

using Durnek.Launcher.Core.Patching;

namespace Durnek.Launcher.Tests;

/// <summary>Content-defined chunking.</summary>
public class ChunkerTests
{
    private static readonly ChunkerOptions Small = new(1024, 4096, 16384);

    private static byte[] RandomBytes(int length, int seed)
    {
        byte[] data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    [Fact]
    public void Split_CoversTheWholeInputWithinSizeLimits()
    {
        byte[] data = RandomBytes(300_000, 1);
        List<ChunkInfo> chunks = Chunker.Split(new MemoryStream(data), Small).ToList();

        Assert.Equal(data.Length, chunks.Sum(c => c.Length));
        long expectedOffset = 0;
        foreach (ChunkInfo chunk in chunks)
        {
            Assert.Equal(expectedOffset, chunk.Offset);
            Assert.InRange(chunk.Length, 1, Small.MaxSize);
            Assert.Equal(Hashing.Sha256Hex(data.AsSpan((int)chunk.Offset, chunk.Length)), chunk.Sha256);
            expectedOffset += chunk.Length;
        }
        Assert.All(chunks.SkipLast(1), c => Assert.True(c.Length >= Small.MinSize));
    }

    [Fact]
    public void Split_IsDeterministic()
    {
        byte[] data = RandomBytes(100_000, 2);
        var first = Chunker.Split(new MemoryStream(data), Small).Select(c => c.Sha256).ToList();
        var second = Chunker.Split(new MemoryStream(data), Small).Select(c => c.Sha256).ToList();
        Assert.Equal(first, second);
    }

    [Fact]
    public void Split_AnInsertNearTheStartKeepsMostLaterChunks()
    {
        byte[] original = RandomBytes(400_000, 3);
        byte[] edited = [.. original.AsSpan(0, 5000), .. "inserted bytes"u8, .. original.AsSpan(5000)];

        HashSet<string> before = Chunker.Split(new MemoryStream(original), Small).Select(c => c.Sha256).ToHashSet();
        List<string> after = Chunker.Split(new MemoryStream(edited), Small).Select(c => c.Sha256).ToList();

        int reused = after.Count(before.Contains);
        Assert.True(reused >= after.Count - 3, $"only {reused} of {after.Count} chunks were reused");
    }

    [Fact]
    public void Split_HandlesEmptyAndTinyInputs()
    {
        Assert.Empty(Chunker.Split(new MemoryStream([]), Small));
        var one = Chunker.Split(new MemoryStream([1, 2, 3]), Small).ToList();
        Assert.Single(one);
        Assert.Equal(3, one[0].Length);
    }
}
