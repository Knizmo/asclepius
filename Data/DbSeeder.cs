using System.Security.Cryptography;
using System.Text;
using Asclepius.Models;
using Bogus;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Asclepius.Data;

public static class DbSeeder
{
    public const int RandomSeed = 42;
    public const int PatientCount = 3200;
    public const string DefaultPassword = "Asclepius!Passw0rd123";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var scoped = scope.ServiceProvider;

        var context = scoped.GetRequiredService<ApplicationDbContext>();
        var userManager = scoped.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scoped.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        await context.Database.MigrateAsync(cancellationToken);

        await EnsureRolesAsync(roleManager, ["Admin", "Doctor", "Patient"]);

        var admin = await EnsureUserAsync(userManager, "admin@asclepius.local", "System Admin", "Admin", DefaultPassword);
        var doctors = await EnsureDoctorsAsync(userManager);
        var patientUsers = await EnsurePatientUsersAsync(userManager);

        // Idempotent: if patients already exist, do not reseed synthetic data.
        if (await context.Patients.AsNoTracking().AnyAsync(cancellationToken))
        {
            logger.LogInformation("DbSeeder: patients already exist; skipping synthetic patient/record/log seed.");
            await EnsurePatientLinksAsync(context, patientUsers, logger, cancellationToken);
            await WarnAboutLegacyPlaintextAsync(context, logger, cancellationToken);
            return;
        }

        Randomizer.Seed = new Random(RandomSeed);
        var now = DateTime.UtcNow;

        var patientFaker = BuildPatientFaker(doctors, now);
        var patients = patientFaker.Generate(PatientCount);

        var previousAutoDetect = context.ChangeTracker.AutoDetectChangesEnabled;
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            await SaveInBatchesAsync(context, patients, batchSize: 500, cancellationToken);

            // Reload patients to get generated IDs while keeping deterministic source fields.
            var patientRows = await context.Patients.AsNoTracking()
                .OrderBy(p => p.NationalIdHash)
                .Select(p => new { p.Id, p.AssignedDoctorId, p.DateOfBirth })
                .ToListAsync(cancellationToken);

            var records = BuildMedicalRecords(patientRows.Select(p => (p.Id, p.AssignedDoctorId, p.DateOfBirth)).ToList(), now);
            await SaveInBatchesAsync(context, records, batchSize: 1000, cancellationToken);

            var auditLogs = BuildAuditLogs(patientRows.Select(p => (p.Id, p.AssignedDoctorId)).ToList(), admin.Id, now);
            await SaveInBatchesAsync(context, auditLogs, batchSize: 500, cancellationToken);
        }
        finally
        {
            context.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            context.ChangeTracker.Clear();
        }

        await EnsurePatientLinksAsync(context, patientUsers, logger, cancellationToken);

        logger.LogInformation(
            "DbSeeder: seeded {Patients} patients, {Records} medical records, {Logs} audit logs (seed={Seed}).",
            await context.Patients.CountAsync(cancellationToken),
            await context.MedicalRecords.CountAsync(cancellationToken),
            await context.AuditLogs.CountAsync(cancellationToken),
            RandomSeed);
    }

    private static async Task EnsureRolesAsync(RoleManager<IdentityRole<Guid>> roleManager, string[] roles)
    {
        foreach (var role in roles)
        {
            if (await roleManager.RoleExistsAsync(role)) continue;
            var result = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            if (!result.Succeeded)
                throw new InvalidOperationException($"Failed to create role '{role}': {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string role,
        string password)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null) return existing;

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            Role = role,
            IsSecurityLocked = false,
            LockedAt = null,
            // Required for Identity lockout and for the watchdog's future lock in #9.
            LockoutEnabled = true
        };

        var create = await userManager.CreateAsync(user, password);
        if (!create.Succeeded)
            throw new InvalidOperationException($"Failed to create user '{email}': {string.Join("; ", create.Errors.Select(e => e.Description))}");

        var addRole = await userManager.AddToRoleAsync(user, role);
        if (!addRole.Succeeded)
            throw new InvalidOperationException($"Failed to assign role '{role}' to '{email}': {string.Join("; ", addRole.Errors.Select(e => e.Description))}");

        return user;
    }

    private static async Task<List<ApplicationUser>> EnsureDoctorsAsync(UserManager<ApplicationUser> userManager)
    {
        var doctors = new List<ApplicationUser>();
        var names = new[]
        {
            "Dr. Amira Benali", "Dr. Karim Haddad", "Dr. Lina Mansour", "Dr. Nadia Bensaid",
            "Dr. Sami Khelifi", "Dr. Yacine Rahmani", "Dr. Salma Ouali", "Dr. Riad Belkacem"
        };

        for (var i = 0; i < names.Length; i++)
        {
            var email = $"dr.{i + 1:00}@asclepius.local";
            doctors.Add(await EnsureUserAsync(userManager, email, names[i], "Doctor", DefaultPassword));
        }

        return doctors;
    }

    private static async Task<List<ApplicationUser>> EnsurePatientUsersAsync(UserManager<ApplicationUser> userManager)
    {
        var names = new[]
        {
            "[SYNTHETIC] Patient One",
            "[SYNTHETIC] Patient Two",
            "[SYNTHETIC] Patient Three"
        };

        var users = new List<ApplicationUser>();
        for (var i = 0; i < names.Length; i++)
        {
            var email = $"patient.{i + 1:00}@asclepius.local";
            users.Add(await EnsureUserAsync(userManager, email, names[i], "Patient", DefaultPassword));
        }

        return users;
    }

    /// <summary>
    /// Links patient.01..03 to three synthetic Patient rows (#8). Idempotent: existing links are kept,
    /// and it picks the lowest unlinked patient ids so repeated runs do not reshuffle the mapping.
    /// </summary>
    private static async Task EnsurePatientLinksAsync(
        ApplicationDbContext context,
        List<ApplicationUser> patientUsers,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var linkedUserIds = await context.Patients.AsNoTracking()
            .Where(p => p.LinkedUserId != null)
            .Select(p => p.LinkedUserId!.Value)
            .ToListAsync(cancellationToken);

        var linked = linkedUserIds.ToHashSet();
        var unlinkedPatients = await context.Patients
            .Where(p => p.LinkedUserId == null)
            .OrderBy(p => p.Id)
            .Take(patientUsers.Count)
            .ToListAsync(cancellationToken);

        var changed = 0;
        foreach (var user in patientUsers)
        {
            if (linked.Contains(user.Id)) continue;
            var next = unlinkedPatients.FirstOrDefault(p => p.LinkedUserId == null);
            if (next is null) break;
            next.LinkedUserId = user.Id;
            linked.Add(user.Id);
            changed++;
        }

        if (changed > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("DbSeeder: linked {Count} patient login account(s) to synthetic records.", changed);
        }
    }

    private static Faker<Patient> BuildPatientFaker(List<ApplicationUser> doctors, DateTime now)
    {
        var bloodTypes = new[] { "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" };
        var index = 0;

        return new Faker<Patient>("en")
            .StrictMode(false)
            .RuleFor(p => p.Id, _ => 0)
            .RuleFor(p => p.FullName, f =>
            {
                var name = f.Name.FullName();
                return $"[SYNTHETIC] {name}";
            })
            .RuleFor(p => p.DateOfBirth, f => f.Date.Past(80, now.AddYears(-1)).Date)
            .RuleFor(p => p.BloodType, f => f.PickRandom(bloodTypes))
            .RuleFor(p => p.AssignedDoctorId, f => f.PickRandom(doctors).Id)
            .RuleFor(p => p.EncryptedNationalId, _ => string.Empty)   // filled below: plaintext, encrypted by the EF converter
            .RuleFor(p => p.NationalIdHash, _ => string.Empty)
            .FinishWith((_, p) =>
            {
                index++;
                var syntheticNationalId = $"SYN-{index:000000}";
                p.NationalIdHash = Sha256Hex(syntheticNationalId);
                // Plaintext here; ApplicationDbContext's converter stores it as v1:base64 AES-GCM (#6).
                p.EncryptedNationalId = syntheticNationalId;
            });
    }

    private static List<MedicalRecord> BuildMedicalRecords(
        List<(int Id, Guid AssignedDoctorId, DateTime DateOfBirth)> patients,
        DateTime now)
    {
        var faker = new Faker("en");
        var diagnoses = new[]
        {
            "Type 2 diabetes mellitus", "Essential hypertension", "Asthma, mild persistent",
            "Seasonal allergic rhinitis", "Acute bronchitis", "Migraine without aura",
            "Lower back pain", "Hypothyroidism", "Iron deficiency anemia", "Gastroesophageal reflux disease",
            "Generalized anxiety disorder", "Atopic dermatitis", "Osteoarthritis of knee", "Urinary tract infection"
        };
        var prescriptions = new[]
        {
            "Metformin 500mg BID", "Lisinopril 10mg daily", "Albuterol inhaler PRN",
            "Cetirizine 10mg daily", "Amoxicillin 500mg TID x7d", "Sumatriptan 50mg PRN",
            "Ibuprofen 400mg PRN", "Levothyroxine 50mcg daily", "Ferrous sulfate 325mg daily",
            "Omeprazole 20mg daily", "Sertraline 25mg daily", "Hydrocortisone 1% cream BID",
            "Acetaminophen 500mg PRN", "Nitrofurantoin 100mg BID x5d"
        };

        var records = new List<MedicalRecord>(patients.Count * 2);
        foreach (var patient in patients)
        {
            var count = faker.Random.Int(1, 3);
            for (var i = 0; i < count; i++)
            {
                var createdAt = faker.Date.Between(patient.DateOfBirth.AddYears(1), now).ToUniversalTime();
                records.Add(new MedicalRecord
                {
                    PatientId = patient.Id,
                    DoctorId = patient.AssignedDoctorId,
                    // Plaintext here; the EF converter encrypts both columns on save (#6).
                    EncryptedDiagnosis = faker.PickRandom(diagnoses),
                    EncryptedPrescription = $"{faker.PickRandom(prescriptions)}; notes={faker.Lorem.Sentence(6)}",
                    CreatedAt = createdAt
                });
            }
        }

        return records;
    }

    private static List<AuditLog> BuildAuditLogs(
        List<(int Id, Guid AssignedDoctorId)> patients,
        Guid adminId,
        DateTime now)
    {
        var faker = new Faker("en");
        var logs = new List<AuditLog>(220);
        var actions = new[] { "VIEW_RECORD", "VIEW_RECORD", "VIEW_RECORD", "SAFE_EXPORT" };

        for (var i = 0; i < 220; i++)
        {
            var patient = faker.PickRandom(patients);
            var action = faker.PickRandom(actions);
            logs.Add(new AuditLog
            {
                UserId = faker.Random.Bool(0.85f) ? patient.AssignedDoctorId : adminId,
                PatientIdAccessed = action == "SAFE_EXPORT" ? null : patient.Id,
                ActionType = action,
                IpAddress = $"10.0.{faker.Random.Int(0, 20)}.{faker.Random.Int(2, 250)}",
                Timestamp = faker.Date.Between(now.AddDays(-7), now).ToUniversalTime(),
                RecordsAffectedCount = action == "SAFE_EXPORT" ? faker.Random.Int(1, 25) : 1
            });
        }

        return logs;
    }

    private static async Task SaveInBatchesAsync<TEntity>(ApplicationDbContext context, List<TEntity> entities, int batchSize, CancellationToken cancellationToken)
        where TEntity : class
    {
        for (var i = 0; i < entities.Count; i += batchSize)
        {
            var batch = entities.Skip(i).Take(batchSize).ToList();
            await context.Set<TEntity>().AddRangeAsync(batch, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Rows written before #6 hold 'PLAIN_PENDING_ENCRYPTION:...' instead of ciphertext. They cannot be
    /// read by the encryption converter, so the seeder tells the developer instead of failing at request time.
    /// </summary>
    private static async Task WarnAboutLegacyPlaintextAsync(
        ApplicationDbContext context, ILogger logger, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT (SELECT COUNT(*) FROM Patients WHERE EncryptedNationalId LIKE 'PLAIN_PENDING_ENCRYPTION:%')
                 + (SELECT COUNT(*) FROM MedicalRecords WHERE EncryptedDiagnosis LIKE 'PLAIN_PENDING_ENCRYPTION:%') AS [Value]
            """;

        var legacy = await context.Database.SqlQueryRaw<int>(sql).SingleAsync(cancellationToken);
        if (legacy > 0)
        {
            logger.LogWarning(
                "DbSeeder: {Count} rows still hold pre-#6 plaintext values and will fail to decrypt. " +
                "Reset the development database (docs/ENCRYPTION.md) and reseed.",
                legacy);
        }
    }

    private static string Sha256Hex(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
