// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Security.Cryptography;
using System.Text;

namespace Durnek.Launcher.Core.Patching;

/// <summary>
/// Optional manifest signing with ECDSA P-256 / SHA-256 (built into .NET, no extra packages).
/// <para>
/// Signing proves the manifest was published by the person holding the private key: even if
/// someone takes over the download server, they cannot make the launcher install their files,
/// because they cannot sign a manifest. The signature sits next to the manifest as
/// <c>manifest.json.sig</c>: the base64 of the 64-byte (r||s) signature over the exact manifest bytes.
/// </para>
/// </summary>
public static class ManifestSignature
{
    /// <summary>File name suffix of the signature.</summary>
    public const string Suffix = ".sig";

    /// <summary>Checks <paramref name="signatureText"/> (base64) against the manifest bytes.</summary>
    /// <param name="manifestBytes">The exact bytes of manifest.json.</param>
    /// <param name="signatureText">Content of manifest.json.sig.</param>
    /// <param name="publicKeyBase64">SubjectPublicKeyInfo, base64, as written by <c>durnek-patch keygen</c>.</param>
    public static bool Verify(ReadOnlySpan<byte> manifestBytes, string signatureText, string publicKeyBase64)
    {
        try
        {
            byte[] signature = Convert.FromBase64String(signatureText.Trim());
            if (signature.Length != 64)
                return false;

            using ECDsa key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64.Trim()), out _);
            return key.VerifyData(manifestBytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Signs manifest bytes; returns the base64 text for the .sig file.</summary>
    /// <param name="manifestBytes">The exact bytes of manifest.json.</param>
    /// <param name="privateKeyPem">PKCS#8 PEM, as written by <c>durnek-patch keygen</c>.</param>
    public static string Sign(ReadOnlySpan<byte> manifestBytes, string privateKeyPem)
    {
        using ECDsa key = ECDsa.Create();
        key.ImportFromPem(privateKeyPem);
        byte[] signature = key.SignData(manifestBytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return Convert.ToBase64String(signature);
    }

    /// <summary>Creates a new key pair: the private key as PEM and the public key as base64.</summary>
    public static (string PrivateKeyPem, string PublicKeyBase64) CreateKeyPair()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string privatePem = new string(PemEncoding.Write("PRIVATE KEY", key.ExportPkcs8PrivateKey()));
        string publicBase64 = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        return (privatePem + "\n", publicBase64);
    }

    /// <summary>UTF-8 helper for tests and tools.</summary>
    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
}
