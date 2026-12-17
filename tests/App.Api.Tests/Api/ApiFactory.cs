using App.Api.Platform.Email;
using App.Api.Platform.Settings;
using App.Api.Tests.Database;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace App.Api.Tests.Api;

/// <summary>The real API, connected as app_user to the test database, with a hand-moved clock.</summary>
public sealed class ApiFactory(DatabaseFixture database) : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new(new DateTimeOffset(2026, 12, 15, 6, 0, 0, TimeSpan.Zero));

    public TestFinancialYearLock FinancialYearLock { get; } = new();

    public FakeEmailSender Email { get; } = new();

    public ApiClient CreateApiClient() =>
        new(CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        }));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Keystone", database.AppConnectionString);
        builder.UseSetting("WebApp:PublicUrl", "https://keystone.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IFinancialYearLock>(FinancialYearLock);
            services.AddSingleton<IEmailSender>(Email);
            services.AddSingleton<IEmailQueue>(new ImmediateEmailQueue(Email));
        });
    }
}