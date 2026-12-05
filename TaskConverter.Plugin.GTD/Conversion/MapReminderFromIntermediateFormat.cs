using AutoMapper;
using Ical.Net.CalendarComponents;
using NodaTime;
using TaskConverter.Plugin.GTD.Model;
using TaskConverter.Plugin.GTD.Utils;

namespace TaskConverter.Plugin.GTD.Conversion;

public class MapReminderFromIntermediateFormat(DateTimeZone dateTimeZone) : IValueResolver<Todo, GTDTaskModel, long>
{
    readonly int[] fixedDiffsFromDueDate = [0, 1, 5, 10, 15, 30, 45, 60, 90, 120, 180, 240, 360, 480, 600, 720, 1080, 1440, 2880, 4320, 5760, 7200, 8640, 10080, 20160, 43200];

    public DateTimeZone DateTimeZone { get; } = dateTimeZone;

    public long Resolve(Todo source, GTDTaskModel destination, long destMember, ResolutionContext context)
    {
        var settingsProvider = context.GetSettingsProvider();
        if (source.Alarms?.Count > 1)
        {
            if (settingsProvider.AllowIncompleteMappingIfMoreThanOneItem())
                Console.WriteLine("More than one Alarm, can only convert the first.");
            else
                throw new Exception("More than one Alarm. This is only allowed if AllowIncompleteMappingIfMoreThanOneItem is true.");
        }
        var alarm = source.Alarms?.FirstOrDefault()?.Trigger;
        if (alarm == null)
            return -1;

        if (alarm.DateTime != null)
            return alarm.DateTime.GetInstant(DateTimeZone).ToUnixTimeMilliseconds();

        if (!alarm.Duration.HasValue)
            return -1;
        // attention: alarm.Duration is negative, so we have to invert this here
        var before = (-alarm.Duration.Value).ToTimeSpanUnspecified();

        // GTD's fixed offsets count from the due date, so a start-relative trigger becomes absolute.
        // Without DTSTART (invalid per RFC 5545 3.8.6.3) it falls back to the due date.
        if (IsRelatedToStart(alarm, source) && source.DtStart != null)
            return source.DtStart.GetInstant(DateTimeZone).ToUnixTimeMilliseconds() - (long)before.TotalMilliseconds;

        if (source.Due == null)
            return -1;

        foreach (var fixedDiffFromDueDateInMinutes in fixedDiffsFromDueDate)
        {
            if (fixedDiffFromDueDateInMinutes == before.TotalMinutes)
                return fixedDiffFromDueDateInMinutes;
        }
        return source.Due.GetInstant(DateTimeZone).ToUnixTimeMilliseconds() - (long)before.TotalMilliseconds;
    }

    // RFC 5545: without RELATED a relative trigger counts from the start. Files this converter wrote
    // before it set RELATED=END meant the due date; their X-DGT-* properties give them away.
    // Trigger.Related reads "START" for an absent parameter, so the raw parameter decides.
    // Known limit: a client that edits a converter file and writes a start-relative trigger without
    // RELATED is read as due-relative; that file cannot be told apart from an old one.
    private static bool IsRelatedToStart(Ical.Net.DataTypes.Trigger trigger, Todo source)
    {
        var related = trigger.Parameters.Get("RELATED");
        if (related != null)
            return string.Equals(related, "START", StringComparison.OrdinalIgnoreCase);

        return !source.Properties.Any(p => p.Name.StartsWith("X-DGT-", StringComparison.OrdinalIgnoreCase));
    }
}
