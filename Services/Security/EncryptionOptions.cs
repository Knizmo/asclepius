namespace Asclepius.Services.Security;

/// <summary>
/// Bound from the <c>Encryption</c> configuration section.
/// The key is never committed: appsettings.Development.json, user-secrets or the
/// <c>Encryption__Key</c> environment variable.
/// </summary>
public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    /// <summary>Base64-encoded 32-byte AES-256 key. Generate with <c>openssl rand -base64 32</c>.</summary>
    public string? Key { get; set; }
}
