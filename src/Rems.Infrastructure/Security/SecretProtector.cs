using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure.Security;

/// <summary>
/// AES-256-GCM field encryption for sensitive identifiers. Values are stored as
/// <c>enc:v1:base64(nonce|tag|ciphertext)</c> so the format can be rotated later.
/// A deterministic development key is derived when no key is configured.
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const string Prefix = "enc:v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmSecretProtector(IConfiguration configuration)
    {
        var configured = configuration["Security:FieldEncryptionKey"];
        _key = string.IsNullOrWhiteSpace(configured)
            ? SHA256.HashData(Encoding.UTF8.GetBytes("rems-development-field-key-change-before-production-2026"))
            : ResolveKey(configured);
    }

    public AesGcmSecretProtector(string key)
    {
        _key = ResolveKey(key);
    }

    public string? Protect(string? plaintext)
    {
        if (string.IsNullOrEmpty(plaintext)) return plaintext;
        if (plaintext.StartsWith(Prefix, StringComparison.Ordinal)) return plaintext;

        var bytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[bytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, bytes, cipher, tag);

        var payload = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(payload, 0);
        tag.CopyTo(payload, NonceSize);
        cipher.CopyTo(payload, NonceSize + TagSize);

        return Prefix + Convert.ToBase64String(payload);
    }

    public string? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue)) return protectedValue;
        if (!protectedValue.StartsWith(Prefix, StringComparison.Ordinal)) return protectedValue;

        var payload = Convert.FromBase64String(protectedValue[Prefix.Length..]);
        if (payload.Length <= NonceSize + TagSize) return protectedValue;

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);

        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] ResolveKey(string value)
    {
        // Accept either a base64 32-byte key or a passphrase that is hashed to 32 bytes.
        try
        {
            var decoded = Convert.FromBase64String(value);
            if (decoded.Length == 32) return decoded;
        }
        catch (FormatException)
        {
            // Not base64: fall through to hashing.
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }
}
