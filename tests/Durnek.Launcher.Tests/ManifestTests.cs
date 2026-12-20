// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial

using System.Text;
using Durnek.Launcher.Core.Patching;

namespace Durnek.Launcher.Tests;

/// <summary>Manifest parsing, validation, hashing and signatures.</summary>
public class ManifestTests
{
    private const string HashA = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"; // SHA-256("abc")
    private const string HashB = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824"; // SHA-256("hello")

    private static string Manifest(string files, string schema = PatchManifest.SchemaV1)
        => $$"""{ "schema": "{{schema}}", "version": "1.0.0", "release": 3, "channel": "stable", "files": [ {{files}} ] }""";

    private static ManifestParser.Result Parse(string json) => ManifestParser.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Sha256_MatchesKnownValues()
    {
        Assert.Equal(HashA, Hashing.Sha256Hex("abc"u8));
        Assert.Equal(HashB, Hashing.Sha256Hex("hello"u8));
        Assert.True(Hashing.IsSha256Hex(HashA));
        Assert.False(Hashing.IsSha256Hex(HashA.ToUpperInvariant()));
        Assert.False(Hashing.IsSha256Hex(HashA[..63]));
    }

    [Fact]
    public void Parse_AcceptsWholeAndChunkedFiles()
    {
        var result = Parse(Manifest($$"""
            { "path": "App.exe", "sizeBytes": 3, "sha256": "{{HashA}}" },
            { "path": "Data/world.pak", "sizeBytes": 8, "sha256": "{{HashB.ToUpperInvariant()}}",
              "chunks": [ { "sha256": "{{HashA}}", "sizeBytes": 3 }, { "sha256": "{{HashB}}", "sizeBytes": 5 } ] }
            """));

        Assert.True(result.IsValid, string.Join(" ", result.Errors));
        PatchManifest manifest = result.Manifest!;
        Assert.Equal(3, manifest.Release);
        Assert.Equal(2, manifest.Files.Count);
        Assert.False(manifest.Files[0].IsChunked);
        Assert.True(manifest.Files[1].IsChunked);
        Assert.Equal(HashB, manifest.Files[1].Sha256); // normalised to lower case
        Assert.Equal(11, manifest.TotalBytes);
    }

    [Theory]
    [InlineData("../evil.dll")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/system32/x.dll")]
    [InlineData("Data\\x.pak")]
    [InlineData("Data//x.pak")]
    [InlineData("Data/./x.pak")]
    [InlineData(".durnek/state.json")]
    [InlineData("name. ")]
    public void Parse_RejectsUnsafePaths(string path)
    {
        var result = Parse(Manifest($$"""{ "path": "{{path.Replace("\\", "\\\\")}}", "sizeBytes": 3, "sha256": "{{HashA}}" }"""));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Parse_RejectsUnknownSchemaBadHashesAndDuplicates()
    {
        Assert.False(Parse(Manifest("", schema: "other.v9")).IsValid);
        Assert.False(Parse(Manifest("""{ "path": "a.txt", "sizeBytes": 3, "sha256": "nothex" }""")).IsValid);
        Assert.False(Parse(Manifest($$"""
            { "path": "a.txt", "sizeBytes": 3, "sha256": "{{HashA}}" },
            { "path": "A.TXT", "sizeBytes": 3, "sha256": "{{HashA}}" }
            """)).IsValid);
        Assert.False(Parse("{ not json").IsValid);
    }

    [Fact]
    public void Parse_RejectsChunksThatDoNotAddUp()
    {
        var result = Parse(Manifest($$"""
            { "path": "big.pak", "sizeBytes": 100, "sha256": "{{HashA}}", "chunks": [ { "sha256": "{{HashA}}", "sizeBytes": 3 } ] }
            """));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("add up", StringComparison.Ordinal));
    }

    [Fact]
    public void Signature_RoundTripsAndDetectsTampering()
    {
        (string privatePem, string publicKey) = ManifestSignature.CreateKeyPair();
        byte[] manifest = Encoding.UTF8.GetBytes(Manifest(""));
        string signature = ManifestSignature.Sign(manifest, privatePem);

        Assert.True(ManifestSignature.Verify(manifest, signature, publicKey));

        byte[] tampered = (byte[])manifest.Clone();
        tampered[^3] ^= 1;
        Assert.False(ManifestSignature.Verify(tampered, signature, publicKey));

        (_, string otherKey) = ManifestSignature.CreateKeyPair();
        Assert.False(ManifestSignature.Verify(manifest, signature, otherKey));
        Assert.False(ManifestSignature.Verify(manifest, "not base64!", publicKey));
    }
}
