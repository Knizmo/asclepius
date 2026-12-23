using Asclepius.Models;
using Asclepius.Services.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Asclepius.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    /// <summary>
    /// Column encryption for the <c>Encrypted*</c> fields. Applied as a value converter in
    /// <see cref="OnModelCreating"/>, so callers hand over plaintext and the database only ever
    /// stores <c>v1:base64(...)</c> ciphertext.
    /// </summary>
    private readonly IEncryptionService _encryption;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IEncryptionService encryption)
        : base(options)
    {
        _encryption = encryption;
    }

    /// <summary>
    /// One converter instance is reused for every encrypted column. The service is a singleton,
    /// so it is safe for the cached EF model to hold a reference to it.
    /// </summary>
    private ValueConverter<string, string> EncryptedString => new(
        plainText => _encryption.Encrypt(plainText),
        cipherText => _encryption.Decrypt(cipherText));

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<MedicalRecord> MedicalRecords => Set<MedicalRecord>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SecurityAlert> SecurityAlerts => Set<SecurityAlert>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            entity.Property(u => u.Role).HasMaxLength(50).IsRequired();
            entity.Property(u => u.IsSecurityLocked).IsRequired();
            entity.Property(u => u.LockedAt);
        });

        builder.Entity<Patient>(entity =>
        {
            entity.ToTable("Patients");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.NationalIdHash).HasMaxLength(128).IsRequired();
            // Encrypted at rest (#6). Plaintext in C#, ciphertext in the column.
            entity.Property(p => p.EncryptedNationalId).HasConversion(EncryptedString).IsRequired();
            entity.Property(p => p.FullName).HasMaxLength(200).IsRequired();
            entity.Property(p => p.DateOfBirth).IsRequired();
            entity.Property(p => p.BloodType).HasMaxLength(10).IsRequired();
            entity.Property(p => p.AssignedDoctorId).IsRequired();

            entity.Property(p => p.LinkedUserId);

            entity.HasIndex(p => p.AssignedDoctorId);
            entity.HasIndex(p => p.NationalIdHash).IsUnique();
            entity.HasIndex(p => p.LinkedUserId)
                .IsUnique()
                .HasFilter("[LinkedUserId] IS NOT NULL");

            entity.HasOne(p => p.AssignedDoctor)
                .WithMany(u => u.AssignedPatients)
                .HasForeignKey(p => p.AssignedDoctorId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.LinkedUser)
                .WithMany()
                .HasForeignKey(p => p.LinkedUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MedicalRecord>(entity =>
        {
            entity.ToTable("MedicalRecords");
            entity.HasKey(m => m.Id);

            entity.Property(m => m.PatientId).IsRequired();
            entity.Property(m => m.DoctorId).IsRequired();
            entity.Property(m => m.EncryptedDiagnosis).HasConversion(EncryptedString).IsRequired();
            entity.Property(m => m.EncryptedPrescription).HasConversion(EncryptedString).IsRequired();
            entity.Property(m => m.CreatedAt).IsRequired();

            entity.HasIndex(m => m.PatientId);
            entity.HasIndex(m => m.DoctorId);
            entity.HasIndex(m => m.CreatedAt);

            entity.HasOne(m => m.Patient)
                .WithMany(p => p.MedicalRecords)
                .HasForeignKey(m => m.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.Doctor)
                .WithMany()
                .HasForeignKey(m => m.DoctorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.UserId).IsRequired();
            entity.Property(a => a.PatientIdAccessed);
            entity.Property(a => a.ActionType).HasMaxLength(100).IsRequired();
            entity.Property(a => a.IpAddress).HasMaxLength(64).IsRequired();
            entity.Property(a => a.Timestamp).IsRequired();
            entity.Property(a => a.RecordsAffectedCount).IsRequired();
            entity.Property(a => a.TargetUserId);
            entity.Property(a => a.IsScanned).IsRequired();
            entity.Property(a => a.ScannedAt);

            entity.HasIndex(a => a.UserId);
            entity.HasIndex(a => a.TargetUserId);
            entity.HasIndex(a => a.PatientIdAccessed);
            entity.HasIndex(a => a.ActionType);
            entity.HasIndex(a => a.Timestamp);
            // Watchdog cycle queries WHERE IsScanned = 0; without this it degrades to a table scan.
            entity.HasIndex(a => a.IsScanned);

            entity.HasOne(a => a.User)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.TargetUser)
                .WithMany()
                .HasForeignKey(a => a.TargetUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Patient)
                .WithMany()
                .HasForeignKey(a => a.PatientIdAccessed)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SecurityAlert>(entity =>
        {
            entity.ToTable("SecurityAlerts");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.TargetUserId).IsRequired();
            entity.Property(s => s.Severity).HasMaxLength(50).IsRequired();
            entity.Property(s => s.Reason).HasMaxLength(500).IsRequired();
            entity.Property(s => s.AnomalyScore).IsRequired();
            entity.Property(s => s.IsResolved).IsRequired();
            entity.Property(s => s.DetectedAt).IsRequired();
            entity.Property(s => s.Status).HasMaxLength(30).IsRequired();

            entity.HasIndex(s => s.TargetUserId);
            entity.HasIndex(s => s.IsResolved);
            entity.HasIndex(s => s.DetectedAt);
            entity.HasIndex(s => s.Severity);

            entity.HasOne(s => s.TargetUser)
                .WithMany(u => u.SecurityAlerts)
                .HasForeignKey(s => s.TargetUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
