using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Asclepius.Services.Security;

/// <summary>
/// AES-256-GCM column encryption.
///
/// Stored format: <c>v1:base64(nonce[12] | tag[16] | ciphertext)</c>
/// - GCM authenticates the data, so a tampered row fails to decrypt instead of returning garbage.
/// - A random 96-bit nonce per value means identical diagnoses do not produce identical ciphertext.
/// - The <c>v1</c> prefix is there so a key or algorithm change can be rolled out per row.
/// </summary>
public sealed class AesGcmEncryptionService : IEncryptionService
{
    public const string CurrentVersion = "v1";

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    private readonly byte[] _key;

    public AesGcmEncryptionService(IOptions<EncryptionOptions> options)
    {
        var configured = options.Value.Key;
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                "Encryption:Key is not configured. Column encryption cannot run without it. " +
                "Generate a key with `openssl rand -base64 32` and put it in appsettings.Development.json " +
                "(gitignored), user-secrets, or the Encryption__Key environment variable. Never commit it.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(configured);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                "Encryption:Key must be base64. Generate one with `openssl rand -base64 32`.", ex);
        }

        if (key.Length != KeySize)
        {
            throw new InvalidOperationException(
                $"Encryption:Key must decode to {KeySize} bytes for AES-256; got {key.Length}. " +
                "Generate one with `openssl rand -base64 32`.");
        }

        _key = key;
    }

    public string Encrypt(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        var plain = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipher = new byte[plain.Length];

        using (var aes = new AesGcm(_key, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        var payload = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(payload, 0);
        tag.CopyTo(payload, NonceSize);
        cipher.CopyTo(payload, NonceSize + TagSize);

        return $"{CurrentVersion}:{Convert.ToBase64String(payload)}";
    }

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;

        var colon = cipherText.IndexOf(':');
        if (colon <= 0)
        {
            throw new CryptographicException(
                "Value is not in the expected 'v1:<base64>' ciphertext format. " +
                "Rows written before #6 were plaintext ('PLAIN_PENDING_ENCRYPTION:...'); " +
                "reset the development database and reseed (see docs/ENCRYPTION.md).");
        }

        var version = cipherText[..colon];
        if (!string.Equals(version, CurrentVersion, StringComparison.Ordinal))
        {
            throw new CryptographicException($"Unsupported ciphertext version '{version}'.");
        }

        var payload = Convert.FromBase64String(cipherText[(colon + 1)..]);
        if (payload.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Ciphertext payload is shorter than a nonce plus an auth tag.");
        }

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using (var aes = new AesGcm(_key, TagSize))
        {
            // Throws CryptographicException when the tag does not match: wrong key or tampered row.
            aes.Decrypt(nonce, cipher, tag, plain);
        }

        return Encoding.UTF8.GetString(plain);
    }
}
