namespace Asclepius.Services.DLP;

/// <summary>Hides the personal data (PII) of a patient before it leaves the app in an export.</summary>
public static class PiiMasker
{
    // "Amira Benali" -> "A*** B***". Tags such as "[SYNTHETIC]" are dropped.
    public static string Name(string fullName) => string.Join(' ', fullName
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(word => char.IsLetter(word[0]))
        .Select(word => word[0] + "***"));

    // "SYN-000042" -> "********42"
    public static string NationalId(string id) =>
        id.Length <= 2 ? "***" : new string('*', id.Length - 2) + id[^2..];

    // Only the year: enough for statistics, not enough to identify someone.
    public static string BirthDate(DateTime date) => date.Year.ToString();
}
