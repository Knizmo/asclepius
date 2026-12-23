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

    public static byte[] ToCsv(IEnumerable<ExportRow> rows)
    {
        var csv = new StringBuilder("PatientId,Name,NationalId,BirthYear,BloodType,Records\r\n");
        foreach (var r in rows)
            csv.Append($"{r.PatientId},{r.Name},{r.NationalId},{r.BirthYear},{r.BloodType},{r.Records}\r\n");

        // The BOM at the start tells Excel the file is UTF-8, so accents are displayed correctly.
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }
}
