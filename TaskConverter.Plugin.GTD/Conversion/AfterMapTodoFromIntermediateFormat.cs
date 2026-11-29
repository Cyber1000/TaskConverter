using NodaTime;
using AutoMapper;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using TaskConverter.Plugin.GTD.Model;
using TaskConverter.Plugin.GTD.Utils;
using Period = TaskConverter.Plugin.GTD.Model.Period;

namespace TaskConverter.Plugin.GTD.Conversion;

public class AfterMapTodoFromIntermediateFormat : IMappingAction<Todo, GTDTaskModel>
{
    public void Process(Todo source, GTDTaskModel destination, ResolutionContext context)
    {
        MapHide(source, destination, context.GetSettingsProvider().CurrentDateTimeZone);
        MapFloatingDate(source, destination);
        MapStarred(source, destination);
        MapRepetition(source, destination, context);
        MapTaskType(source, destination);
        MapCompletedPrecision(source, destination);
        MapDueDateProject(source, destination, context);
        MapPriority(source, destination);
    }

    /// <summary>
    /// Low and None both become the standard's 0, so the carried value is the only way to tell them
    /// apart. Without it - a calendar from a foreign client - the range mapping stands.
    /// </summary>
    private static void MapPriority(Todo source, GTDTaskModel destination)
    {
        if (Enum.TryParse<Priority>(source.Properties.Get<string>(IntermediateFormatPropertyNames.Priority), ignoreCase: true, out var carriedPriority))
            destination.Priority = carriedPriority;
    }

    private static void MapDueDateProject(Todo source, GTDTaskModel destination, ResolutionContext context)
    {
        var dueDateProject = source.Properties.GetCalDateTime(IntermediateFormatPropertyNames.DueDateProject);
        if (dueDateProject != null)
            destination.DueDateProject = dueDateProject.GetLocalDateTime(context.GetSettingsProvider().CurrentDateTimeZone);
    }

    private static void MapTaskType(Todo source, GTDTaskModel destination)
    {
        if (Enum.TryParse<TaskType>(source.Properties.Get<string>(IntermediateFormatPropertyNames.TaskType), ignoreCase: true, out var taskType))
            destination.Type = taskType;
    }

    private static void MapCompletedPrecision(Todo source, GTDTaskModel destination)
    {
        if (destination.Completed.HasValue)
            destination.Completed = destination.Completed.Value.PlusMilliseconds(MapPrecisionFromIntermediateFormat.GetMilliseconds(source, IntermediateFormatPropertyNames.CompletedMilliseconds));
    }

    private static void MapFloatingDate(Todo source, GTDTaskModel destination)
    {
        if (bool.TryParse(source.Properties.Get<string>(IntermediateFormatPropertyNames.DueFloat), out var floating) && floating)
            destination.Floating = floating;

        // In the data the two are independent: 124 tasks are floating without being OptionallyOn.
        // Deriving one from the other is only a fallback for a calendar that carries neither.
        if (Enum.TryParse<DueDateModifier>(source.Properties.Get<string>(IntermediateFormatPropertyNames.DueDateModifier), ignoreCase: true, out var carriedModifier))
            destination.DueDateModifier = carriedModifier;
        else if (destination.Floating)
            destination.DueDateModifier = DueDateModifier.OptionallyOn;
    }

    private static void MapStarred(Todo source, GTDTaskModel destination)
    {
        if (bool.TryParse(source.Properties.Get<string>(IntermediateFormatPropertyNames.Starred), out var starred) && starred)
        {
            destination.Starred = starred;
        }
    }

    private static void MapRepetition(Todo source, GTDTaskModel destination, ResolutionContext context)
    {
        var settingsProvider = context.GetSettingsProvider();

        // 192 tasks in the backup carry a RepeatFrom without repeating at all, so comparing start and
        // due date cannot reconstruct it. The comparison stays as a fallback for foreign calendars.
        if (Enum.TryParse<GTDRepeatFrom>(source.Properties.Get<string>(IntermediateFormatPropertyNames.RepeatFrom), ignoreCase: true, out var carriedRepeatFrom))
            destination.RepeatFrom = carriedRepeatFrom;
        else if (source.RecurrenceRule == null)
            destination.RepeatFrom = GTDRepeatFrom.FromDueDate;
        else
            destination.RepeatFrom = source.Start?.Equals(source.Due) ?? true ? GTDRepeatFrom.FromDueDate : GTDRepeatFrom.FromCompletion;

        // RecurrenceRule silently returns only the first of several RRULEs; the raw properties still
        // hold all of them, so count there.
        if (source.Properties.AllOf("RRULE").Count() > 1)
        {
            if (settingsProvider.AllowIncompleteMappingIfMoreThanOneItem())
                Console.WriteLine("More than one RecurrenceRule, can only convert the first.");
            else
                throw new Exception("More than one RecurrenceRule. This is only allowed if AllowIncompleteMappingIfMoreThanOneItem is true.");
        }
        destination.RepeatNew = CreateGTDRepeatInfoModel(source.RecurrenceRule);
    }

    private static void MapHide(Todo source, GTDTaskModel destination, DateTimeZone timeZone)
    {
        var hideUntil = source.Properties.GetCalDateTime(IntermediateFormatPropertyNames.HideUntil);
        if (hideUntil != null)
            destination.HideUntil = hideUntil.GetInstant(timeZone).ToUnixTimeMilliseconds();
    }

    private static GTDRepeatInfoModel? CreateGTDRepeatInfoModel(RecurrenceRule? recurrencePattern)
    {
        if (recurrencePattern == null)
            return null;

        var weekdaySetPattern = recurrencePattern.ByDay.ToRepeatPattern();
        if (weekdaySetPattern != RepeatPattern.Interval)
            return new GTDRepeatInfoModel(weekdaySetPattern);

        var period = recurrencePattern.Frequency switch
        {
            FrequencyType.Daily => Period.Day,
            FrequencyType.Weekly => Period.Week,
            FrequencyType.Monthly => Period.Month,
            FrequencyType.Yearly => Period.Year,
            _ => throw new ArgumentOutOfRangeException($"{recurrencePattern.Frequency} not supported"),
        };

        return new GTDRepeatInfoModel(recurrencePattern.Interval, period);
    }
}
