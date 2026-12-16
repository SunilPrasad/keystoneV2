using System.Globalization;

using App.Domain.Settings;

using FluentValidation;

namespace App.Api.Features.Company;

/// <summary>Input shape only; rules that need the company's data (lock, past month) are in the handler.</summary>
public sealed class UpdateCompanySettingsValidator : AbstractValidator<UpdateCompanySettingsRequest>
{
    public const string NameMessage = "Enter the company name.";

    public UpdateCompanySettingsValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CompanyNameRules.Normalise(name) is not null)
            .WithMessage(NameMessage);
        RuleFor(request => request.TimeZone)
            .Must(zone => zone is not null && CompanyCalendar.TryFindTimeZone(zone, out _))
            .WithMessage("Choose a time zone from the list.");
        RuleFor(request => request.FinancialYearStartMonth)
            .InclusiveBetween(1, 12)
            .WithMessage("Choose the month the financial year starts.");
        RuleFor(request => request.WeeklyOffDay)
            .IsInEnum()
            .When(request => request.WeeklyOffDay is not null)
            .WithMessage("Choose a day of the week.");
        RuleFor(request => request.WeeklyOffFromMonth)
            .Must(month => DateOnly.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithMessage("Choose the month the weekly off day applies from.");
    }
}