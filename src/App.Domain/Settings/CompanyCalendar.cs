namespace App.Domain.Settings;

/// <summary>Business dates in the company's own time zone (REQ-SETUP-001 AC-5). The caller supplies the clock.</summary>
public static class CompanyCalendar
{
    public static DateOnly Today(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
    }

    /// <summary>True when <paramref name="timeZoneId"/> is a time zone this server knows, for example Asia/Kolkata.</summary>
    public static bool TryFindTimeZone(string timeZoneId, out TimeZoneInfo timeZone)
    {
        timeZone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}