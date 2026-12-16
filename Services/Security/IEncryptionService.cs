namespace Asclepius.Services.Security;

/// <summary>
/// Column-level encryption for the fields the class diagram marks as <c>Encrypted*</c>.
/// Matches <c>IEncryptionService</c> in docs/diagrams/classes_diagram.puml.
/// </summary>
public interface IEncryptionService
{
    /// <summary>Encrypts plaintext for storage. Fresh nonce per call: two equal inputs give different ciphertext.</summary>
    string Encrypt(string plainText);

    /// <summary>Decrypts a value produced by <see cref="Encrypt"/>.</summary>
    string Decrypt(string cipherText);
}
