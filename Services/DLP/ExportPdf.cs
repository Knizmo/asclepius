using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Asclepius.Services.DLP;

/// <summary>Draws the masked rows as an A4 table (#10).</summary>
public static class ExportPdf
{
    // QuestPDF asks every project to declare its license. Community is the free one.
    static ExportPdf() => QuestPDF.Settings.License = LicenseType.Community;

    public static byte[] Create(IReadOnlyList<ExportRow> rows) => Document.Create(document => document.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.Margin(40);
        page.DefaultTextStyle(style => style.FontSize(10));

        page.Header().PaddingBottom(12).Text($"Asclepius - Safe export ({rows.Count} patients, masked data)").FontSize(14).Bold();

        page.Content().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                for (var i = 0; i < 6; i++) columns.RelativeColumn();
            });

            // The header row is repeated on every page.
            table.Header(header =>
            {
                foreach (var title in new[] { "Patient", "Name", "National ID", "Birth year", "Blood type", "Records" })
                    header.Cell().BorderBottom(1).PaddingVertical(4).Text(title).Bold();
            });

            foreach (var r in rows)
                foreach (var value in new[] { $"{r.PatientId}", r.Name, r.NationalId, r.BirthYear, r.BloodType, $"{r.Records}" })
                    table.Cell().PaddingVertical(3).Text(value);
        });

        page.Footer().AlignCenter().Text(text =>
        {
            text.CurrentPageNumber();
            text.Span(" / ");
            text.TotalPages();
        });
    })).GeneratePdf();
}
