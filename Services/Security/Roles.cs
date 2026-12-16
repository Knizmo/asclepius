namespace Asclepius.Services.Security;

/// <summary>
/// The three roles used by the app. Kept in one place so controllers, policies and the
/// seeder cannot drift apart on spelling.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Doctor = "Doctor";
    public const string Patient = "Patient";

    public static readonly string[] All = [Admin, Doctor, Patient];
}
