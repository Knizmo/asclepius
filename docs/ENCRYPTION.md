# Column Encryption (AES-256-GCM)

Implemented in #6 (W2-02). Protects the fields the class diagram marks `Encrypted*` so a database dump, backup or `SELECT *` shows ciphertext only.

## What is encrypted

| Table | Column | Stored as |
| --- | --- | --- |
| `Patients` | `EncryptedNationalId` | `v1:base64(nonce|tag|ciphertext)` |
| `MedicalRecords` | `EncryptedDiagnosis` | same |
| `MedicalRecords` | `EncryptedPrescription` | same |

Deliberately **not** encrypted:

| Column | Why |
| --- | --- |
| `Patients.NationalIdHash` | SHA-256 of the synthetic national id. One-way, used for lookup/dedupe; encryption would make lookup impossible. |
| `Patients.FullName`, `DateOfBirth`, `BloodType` | Not marked `Encrypted*` in the diagram. Visible in the DB today — a known MVP gap (see Limitations). |
| `ApplicationUser.*`, `AuditLogs.*`, `SecurityAlerts.*` | Identifiers and audit metadata must stay queryable for RBAC, the watchdog and the dashboard. |

## How it works

- `Services/Security/IEncryptionService.cs` — `Encrypt` / `Decrypt`, matching the class diagram.
- `Services/Security/AesGcmEncryptionService.cs` — AES-256-GCM.

Format: `v1:<base64>`, where `<base64>` = 12-byte nonce ‖ 16-byte auth tag ‖ ciphertext.

- A fresh random 96-bit nonce per value, so the same diagnosis encrypted twice yields different ciphertext.
- The GCM tag makes tampering fail loudly: flipping a byte raises `AuthenticationTagMismatchException` instead of returning garbage.
- The `v1` prefix leaves room for key or algorithm rotation per row.

### Applied transparently

`ApplicationDbContext` registers a `ValueConverter<string, string>` on the three columns:

```csharp
entity.Property(p => p.EncryptedNationalId).HasConversion(EncryptedString);
```

Consequences, both intended:

- C# code reads and writes **plaintext**; the provider writes ciphertext. `patient.EncryptedDiagnosis` is a plaintext string in memory despite the name.
- No call site can forget to encrypt, including future code in #8/#9/#10.

Verified properties (scratch harness against SQL Server):

| Check | Result |
| --- | --- |
| Round trip | plaintext in = plaintext out |
| Same input twice | different ciphertext |
| Raw column | `v1:...`, unreadable, decrypts to the original |
| No-op `SaveChanges` | ciphertext unchanged (no spurious re-encryption) |
| Unrelated column update | encrypted columns untouched |
| Real value change | ciphertext changes, decrypts to the new value |
| Single-byte tamper | detected (`AuthenticationTagMismatchException`) |

## Keys

Read from configuration section `Encryption:Key` (base64, 32 bytes).

**Never commit the key.** Put it in `appsettings.Development.json` (gitignored), user-secrets, or an environment variable:

```bash
openssl rand -base64 32          # generate
export Encryption__Key="<value>" # or ASP.NET user-secrets
```

Missing or malformed key = the app fails at startup with an explicit message, rather than on the first patient read. `dotnet ef` commands also need the key, because the design-time host builds the same DbContext.

Production would move the key to a secret store (Key Vault, Vault, Kubernetes secret) and share it across instances; losing it makes existing ciphertext unrecoverable.

## Search and sort implications

Encrypted columns cannot be used in SQL:

- `WHERE`, `ORDER BY`, `GROUP BY`, `LIKE`, `Contains`, `StartsWith` on these columns either fail to translate or compare ciphertext. EF throws for non-translatable queries.
- Lookups must go through `NationalIdHash` (already indexed and unique), never `EncryptedNationalId`.
- Reports that sort by diagnosis or patient name must sort in memory **after** fetching the authorized rows, or add a deliberate, documented surrogate column (not done here).
- No blind-index / searchable-encryption scheme is implemented. If product needs `WHERE diagnosis = '...'`, that is a separate design decision with its own leakage trade-offs.

## Existing data

Rows written before #6 hold `PLAIN_PENDING_ENCRYPTION:...` and will not decrypt. The seeder detects them and logs a warning. Development fix:

```bash
dotnet ef database drop -f
dotnet ef database update
dotnet run -- --seed
```

A real deployment would need a one-off re-encryption job (read plaintext, write back through EF). Not implemented — the only data that exists is synthetic.

## Limitations (say this in the defense)

- Encryption protects data **at rest** (stolen `.mdf`, backup, replica). It does not stop a compromised app process: decryption happens in memory for any code path allowed to read the row.
- `Patients.FullName` is still plaintext, so a DB dump leaks names and dates of birth even though diagnoses are unreadable. Extending the converter to those columns is cheap but changes the diagram contract, so it needs a decision in #13.
- No key rotation is implemented beyond the `v1` version prefix.
- No audit of decryption events; #7 audits access requests instead.
