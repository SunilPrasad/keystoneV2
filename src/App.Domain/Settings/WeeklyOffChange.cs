using App.Domain.Common;

namespace App.Domain.Settings;

/// <summary>From <see cref="FromMonth"/> on, the weekly off day is <see cref="Day"/>; null means no weekly off day.</summary>
public readonly record struct WeeklyOffChange(MonthKey FromMonth, DayOfWeek? Day);