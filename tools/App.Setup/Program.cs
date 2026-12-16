// Operator tool: creates a company with its defaults, ready-made security groups and first Admin (REQ-PLAT-003 AC-9).
// Not part of the app. Usage:
//   KEYSTONE_SETUP_DB="<connection allowed to create companies>" \
//   dotnet run --project tools/App.Setup -- --company "Lisa Home Solutions" --admin-name "Asha" --admin-email asha@example.com
// The password is read from KEYSTONE_ADMIN_PASSWORD, or typed in (not echoed).
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;
using App.Infrastructure.Provisioning;
using App.Infrastructure.Tenancy;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

const int MinimumPasswordLength = 10;

var options = ReadOptions(args);
if (options is null)
{
    Console.Error.WriteLine("Usage: --company <name> --admin-name <name> --admin-email <email>");
    return 1;
}

var connectionString = Environment.GetEnvironmentVariable("KEYSTONE_SETUP_DB");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set KEYSTONE_SETUP_DB to a connection that may create companies.");
    return 1;
}

var password = Environment.GetEnvironmentVariable("KEYSTONE_ADMIN_PASSWORD") ?? ReadHidden("Admin password: ");
if (password.Length < MinimumPasswordLength)
{
    Console.Error.WriteLine($"The password must be at least {MinimumPasswordLength} characters.");
    return 1;
}

var tenantId = Guid.NewGuid();
var builder = new DbContextOptionsBuilder<KeystoneDbContext>();
DatabaseRegistration.Configure(builder, connectionString);
await using var database = new KeystoneDbContext(builder.Options, new FixedTenantContext(tenantId), TimeProvider.System);

var hash = new PasswordHasher<Login>().HashPassword(
    new Login { Email = options.Value.Email, NormalizedEmail = options.Value.Email, PasswordHash = "" }, password);
var created = await CompanyProvisioner.CreateAsync(
    database,
    tenantId,
    new NewCompany(options.Value.Company, options.Value.AdminName, options.Value.Email, hash),
    DateTimeOffset.UtcNow);

Console.WriteLine($"Created company {created.TenantId} with first Admin {created.AdminMemberId}.");
return 0;

static (string Company, string AdminName, string Email)? ReadOptions(string[] args)
{
    string? Value(string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    var company = Value("--company");
    var adminName = Value("--admin-name");
    var email = Value("--admin-email");
    return company is null || adminName is null || email is null ? null : (company, adminName, email);
}

static string ReadHidden(string prompt)
{
    Console.Write(prompt);
    var text = new System.Text.StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return text.ToString();
        }

        if (key.Key == ConsoleKey.Backspace && text.Length > 0)
        {
            text.Length--;
        }
        else if (!char.IsControl(key.KeyChar))
        {
            text.Append(key.KeyChar);
        }
    }
}