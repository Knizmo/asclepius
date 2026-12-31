# Safe Export (DLP, #10)

A doctor can export their own patients as CSV or PDF from **Safe export** (`/Export`). The file is masked, limited in size and recorded in the audit log.

## What is masked

| Field | In the file |
| --- | --- |
| Name | first letter of each word: `A*** B***` |
| National ID | last 2 characters: `********42` |
| Birth date | year only |
| Diagnosis, prescription | never read from the database, never exported |

The patient number, the blood type and the number of records are not masked. The database has no phone, email or address for a patient, so there is no contact data to mask.

`SafeExportService` masks the rows before the CSV or the PDF is created, so both formats get the same masked data.

## CSV format

The CSV uses **tabs** between the values and **UTF-16 LE with a BOM** (#43). Excel splits a comma or a semicolon only when it matches the regional settings of Windows, so a comma file opens in one column on a French PC. Tabs work with every setting.

There is no `sep=` line: it is not data, other programs read it as a row, and with it Excel ignores the BOM and breaks the accents.

To read the file from code, give both options, for example in Python: `pd.read_csv("patients-masked.csv", sep="\t", encoding="utf-16")`.

## Limits

- 100 patients per export.
- 5 exports per hour and per doctor.

Above a limit, the answer is HTTP 429 with a clear message and no file.

## Audit and watchdog

| Case | Audit row |
| --- | --- |
| Export allowed | `SAFE_EXPORT` with the number of patients exported |
| Export refused | `BULK_EXPORT_BLOCKED` with the number of patients requested |

Three refused exports in one hour trigger the `EXPORT_SPREE` rule of the watchdog (#9): a Critical alert, and the account is locked.

## Known limits

- The counters are in memory: they restart with the app, and two servers would count separately.
- Masked data is not anonymous. Someone with access to the database can find a patient again from the patient number.
- The PDF uses QuestPDF under its free Community license, which covers learning projects. A commercial use must check the license again.
