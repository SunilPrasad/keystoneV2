using System.Text.Json.Serialization;

using App.Api.Features.Company;
using App.Api.Features.Deals;
using App.Api.Features.Designations;
using App.Api.Features.Home;
using App.Api.Features.Invitations;
using App.Api.Features.Members;
using App.Api.Features.PasswordReset;
using App.Api.Features.Plan;
using App.Api.Features.Roles;
using App.Api.Features.SignIn;
using App.Api.Features.Teams;
using App.Api.Platform.Audit;
using App.Api.Platform.Authentication;
using App.Api.Platform.Email;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Targets;
using App.Api.Platform.Tenancy;
using App.Infrastructure.Persistence;
using App.Infrastructure.Tenancy;

using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Keystone")
    ?? throw new InvalidOperationException("ConnectionStrings:Keystone is not set (use user secrets locally).");

builder.Services.AddKeystoneDatabase(connectionString);
builder.Services.AddScoped<RequestTenantContext>();
builder.Services.AddScoped<ITenantContext>(services => services.GetRequiredService<RequestTenantContext>());
builder.Services.AddKeystoneSignIn(builder.Configuration);
builder.Services.AddKeystonePermissions();
builder.Services.AddKeystoneEmail(builder.Configuration);
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<CompanyCalendarService>();
builder.Services.AddScoped<MemberRequest>();
builder.Services.AddScoped<IFinancialYearLock, FinancialYearLock>();
builder.Services.AddScoped<TargetRequest>();
builder.Services.AddScoped<TeamTargets>();
builder.Services.AddScoped<DealRequestContext>();
builder.Services.AddSingleton<IValidator<UpdateCompanySettingsRequest>, UpdateCompanySettingsValidator>();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseKeystoneAntiforgery();
app.UseAuthorization();

app.MapSignInEndpoints();
app.MapCompanyEndpoints();
app.MapTeamEndpoints();
app.MapMemberEndpoints();
app.MapTargetEndpoints();
app.MapDealEndpoints();
app.MapHomeEndpoints();
app.MapRoleEndpoints();
app.MapDesignationEndpoints();
app.MapInvitationEndpoints();
app.MapPasswordResetEndpoints();

app.Run();

/// <summary>Entry point; public so the integration tests can host the API.</summary>
public partial class Program;