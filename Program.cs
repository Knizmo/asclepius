using Asclepius.Data;
using Asclepius.Middleware;
using Asclepius.Models;
using Asclepius.Services.DLP;
using Asclepius.Services.Audit;
using Asclepius.Services.Security;
using Asclepius.Services.AI;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Column encryption (#6). The key is never committed: appsettings.Development.json,
// user-secrets, or the Encryption__Key environment variable.
builder.Services.Configure<EncryptionOptions>(
    builder.Configuration.GetSection(EncryptionOptions.SectionName));
builder.Services.AddSingleton<IEncryptionService, AesGcmEncryptionService>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString)
        .AddInterceptors(new AuditLogAppendOnlyInterceptor()));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        // Accounts are created by the seeder or an admin, not by self-registration.
        options.SignIn.RequireConfirmedAccount = false;

        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredUniqueChars = 6;

        // Password guessing: 5 tries, then a 15 minute cooldown.
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddSignInManager<AsclepiusSignInManager>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Auth cookie hardening. LoginPath/AccessDeniedPath point at Identity UI and our own 403 page.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Asclepius.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // HTTPS-only in production
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.LoginPath = "/Identity/Account/Login";
    options.LogoutPath = "/Identity/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ReturnUrlParameter = "returnUrl";

    // Every refused page view is logged and written to AuditLogs (#7). Signed-in user, wrong role:
    options.Events.OnRedirectToAccessDenied = async context =>
    {
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Asclepius.Security.AccessDenied");

        logger.LogWarning(
            "UNAUTHORIZED_ACCESS {Path} by {User} ({Role}); redirecting to {RedirectUri}.",
            context.Request.Path,
            context.HttpContext.User.Identity?.Name ?? "anonymous",
            context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "none",
            context.RedirectUri);

        await context.HttpContext.RequestServices.GetRequiredService<IAuditLogService>()
            .LogAsync(AuditActions.UnauthorizedAccess);

        context.Response.Redirect(context.RedirectUri);
    };

    // Nobody signed in asked for a protected page: same action, logged for the reserved anonymous actor.
    var redirectToLogin = options.Events.OnRedirectToLogin;
    options.Events.OnRedirectToLogin = async context =>
    {
        await context.HttpContext.RequestServices.GetRequiredService<IAuditLogService>()
            .LogAsync(AuditActions.UnauthorizedAccess);

        await redirectToLogin(context);
    };
});

// Revalidate cookies sooner so a security stamp change (admin lock #11, watchdog lock #9) cuts existing sessions quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromSeconds(10);
});

builder.Services.AddAsclepiusAuthorization();

// Safe export (#10). The limiter is a singleton because it must remember the previous exports.
builder.Services.AddScoped<SafeExportService>();
builder.Services.AddSingleton<DownloadRateLimiter>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();

// AI watchdog (#9): background scan of AuditLogs.
builder.Services.Configure<WatchdogOptions>(builder.Configuration.GetSection(WatchdogOptions.SectionName));
builder.Services.AddHttpClient();
builder.Services.AddHostedService<WatchdogWorker>();


builder.Services.AddControllersWithViews();

var app = builder.Build();

// Fail at startup, not on the first patient read, when the key is missing or malformed.
_ = app.Services.GetRequiredService<IEncryptionService>();

var seedOnly = args.Contains("--seed", StringComparer.OrdinalIgnoreCase);
var shouldSeed = seedOnly || app.Environment.IsDevelopment();
if (shouldSeed)
{
    await DbSeeder.SeedAsync(app.Services, app.Logger);
}

// Reserved actor for audit rows with nobody signed in (#7). After the seeder, which applies the migrations.
using (var scope = app.Services.CreateScope())
{
    await AnonymousActor.EnsureAsync(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
}

if (seedOnly)
{
    app.Logger.LogInformation("Seed-only run complete; exiting.");
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditCaptureMiddleware>();

app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
