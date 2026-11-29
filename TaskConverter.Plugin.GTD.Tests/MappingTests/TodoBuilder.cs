using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace TaskConverter.Plugin.GTD.Tests.Utils;

public static class CalendarBuilderExtensions
{
    public static TodoBuilder Todo(this IObjectBuilder _) => new();
}

public class TodoBuilder
{
    public enum StatusEnum
    {
        NeedsAction,
        InProcess,
        Cancelled,
        Completed,
    }

    private string _summary = string.Empty;
    private string? _description;
    private CalDateTime _created = new(DateTime.UtcNow);
    private CalDateTime _lastModified = new(DateTime.UtcNow);
    private readonly IList<string> _categories = [];
    private readonly List<RecurrencePattern> _recurrenceRules = [];
    private readonly List<Alarm> _alarms = [];
    private string _status = ToDoParticipationStatus.InProcess;

    public TodoBuilder()
    {
        WithSummary("Test");
        WithDescription("Test");
        WithCreated(new CalDateTime(DateTime.UtcNow));
        WithLastModified(new CalDateTime(DateTime.UtcNow));
    }

    public TodoBuilder WithSummary(string summary)
    {
        _summary = summary;
        return this;
    }

    public TodoBuilder WithDescription(string description)
    {
        _description = description;
        return this;
    }

    public TodoBuilder WithCreated(CalDateTime created)
    {
        _created = created ?? throw new ArgumentNullException(nameof(created));
        return this;
    }

    public TodoBuilder WithLastModified(CalDateTime lastModified)
    {
        _lastModified = lastModified ?? throw new ArgumentNullException(nameof(lastModified));
        return this;
    }

    public TodoBuilder WithStatus(StatusEnum status)
    {
        switch (status)
        {
            case StatusEnum.NeedsAction:
                _status = ToDoParticipationStatus.NeedsAction;
                break;
            case StatusEnum.InProcess:
                _status = ToDoParticipationStatus.InProcess;
                break;
            case StatusEnum.Cancelled:
                _status = ToDoParticipationStatus.Declined;
                break;
            case StatusEnum.Completed:
                _status = "COMPLETED";
                break;
        }
        return this;
    }

    public TodoBuilder AddRecurrenceRule(RecurrencePattern recurrenceRule)
    {
        _recurrenceRules.Add(recurrenceRule);
        return this;
    }

    public TodoBuilder AddAlarm(Alarm alarm)
    {
        _alarms.Add(alarm);
        return this;
    }

    public TodoBuilder AddCategory(string category)
    {
        _categories.Add(category);
        return this;
    }

    public Todo Build()
    {
        var todo = new Todo
        {
            Summary = _summary,
            Description = _description,
            Created = _created,
            LastModified = _lastModified,
            Categories = _categories,
            Status = _status,
        };
        _alarms.ForEach(a => todo.Alarms.Add(a));
        // Raw properties, because the RecurrenceRule property holds only one rule. RecurrencePattern
        // because that is what the parser produces; Ical.Net 5.2's RecurrenceRule getter throws on a
        // raw property holding the base type.
        _recurrenceRules.ForEach(r => todo.Properties.Add(new CalendarProperty("RRULE", r)));

        return todo;
    }
}
