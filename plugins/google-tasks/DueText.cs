using System.Globalization;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>How a due date reads under a task: "Today", "Tomorrow", "Overdue · 3 Dec", and so on.</summary>
internal static class DueText
{
    /// <summary>
    /// Describes <paramref name="due"/> relative to <paramref name="today"/>. Returns null for no due date.
    /// Dates in the coming week read as the day name; others use the current culture's short month/day form.
    /// </summary>
    internal static string? Describe(DateOnly? due, DateOnly today, CultureInfo? culture = null)
    {
        if (due is not { } date)
        {
            return null;
        }

        culture ??= CultureInfo.CurrentCulture;
        var days = date.DayNumber - today.DayNumber;
        return days switch
        {
            < 0 => "Overdue · " + Short(date, today, culture),
            0 => "Today",
            1 => "Tomorrow",
            < 7 => date.ToString("dddd", culture),
            _ => Short(date, today, culture),
        };
    }

    /// <summary>True when the date has passed; the widget draws those in the accent colour.</summary>
    internal static bool IsOverdue(DateOnly? due, DateOnly today) => due is { } date && date < today;

    private static string Short(DateOnly date, DateOnly today, CultureInfo culture)
    {
        // "MMM d" style from the culture's month/day pattern, plus the year only when it isn't this year.
        var monthDay = date.ToString(culture.DateTimeFormat.MonthDayPattern, culture);
        return date.Year == today.Year ? monthDay : $"{monthDay}, {date.Year}";
    }
}
