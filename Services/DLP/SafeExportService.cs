using System.Text;
using Asclepius.Data;
using Microsoft.EntityFrameworkCore;

namespace Asclepius.Services.DLP;

/// <summary>One line of an export. Personal data is already masked, and there is no medical text.</summary>
public record ExportRow(int PatientId, string Name, string NationalId, string BirthYear, string BloodType, int Records);

/// <summary>Builds the masked exports (#10).</summary>
public class SafeExportService(ApplicationDbContext db)
{
    /// <summary>Reads only the doctor's own patients. Diagnoses and prescriptions are never loaded.</summary>
    public async Task<List<ExportRow>> GetRowsAsync(Guid doctorId, int count)
    {
        var patients = await db.Patients
            .Where(p => p.AssignedDoctorId == doctorId)
            .OrderBy(p => p.Id)
            .Take(count)
            .Select(p => new
            {
                p.Id,
                p.FullName,
                p.EncryptedNationalId,
                p.DateOfBirth,
                p.BloodType,
                Records = p.MedicalRecords.Count
            })
            .ToListAsync();

        return patients.Select(p => new ExportRow(
            p.Id,
            PiiMasker.Name(p.FullName),
            PiiMasker.NationalId(p.EncryptedNationalId),   // decrypted by EF, masked right away
            PiiMasker.BirthDate(p.DateOfBirth),
            p.BloodType,
            p.Records)).ToList();
    }

    /// <summary>
    /// Tabs and UTF-16, so Excel makes six columns on every Windows language (#43).
    /// Excel splits commas or semicolons only when they match the regional settings of the PC.
    /// </summary>
    public static byte[] ToCsv(IEnumerable<ExportRow> rows)
    {
        var csv = new StringBuilder("PatientId\tName\tNationalId\tBirthYear\tBloodType\tRecords\r\n");
        foreach (var r in rows)
            csv.Append($"{r.PatientId}\t{r.Name}\t{r.NationalId}\t{r.BirthYear}\t{r.BloodType}\t{r.Records}\r\n");

        // The BOM at the start tells Excel the encoding, so accents are displayed correctly.
        return [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(csv.ToString())];
    }
}
