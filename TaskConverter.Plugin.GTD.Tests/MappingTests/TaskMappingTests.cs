using Ical.Net.Serialization;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using NodaTime;
using TaskConverter.Plugin.Base;
using TaskConverter.Plugin.Base.Utils;
using TaskConverter.Plugin.GTD.Conversion;
using TaskConverter.Plugin.GTD.Model;
using TaskConverter.Plugin.GTD.Tests.Utils;
using TaskConverter.Plugin.GTD.TodoModel;
using TaskConverter.Plugin.GTD.Utils;

namespace TaskConverter.Plugin.GTD.Tests.MappingTests;

public class TaskMappingTests(IConversionService<GTDDataModel> testConverter, IClock clock, IKeyWordMapperService keyWordMapperService) : BaseMappingTests(testConverter, clock)
{
    public enum HideTestCase
    {
        SixMonthsBeforeDue,
        GivenDate,
        DontHide,
    }

    public enum ReminderTestCase
    {
        NoReminder,
        ImmediateReminder,
        ShortReminder,
        MediumReminder,
        LongReminder,
        AbsoluteReminder,
        SlightlyOverLongReminder,
        OverLongReminder,
        SlightlyUnderLongReminder,
        SlightlyOverMediumReminder,
    }

    public enum RepeatTestCase
    {
        EveryDay,
        EveryTwoWeeks,
        EveryThreeMonths,
        EveryFourYears,
        EveryDayLowerCase,
        NoRepeat,
    }

    [Fact]
    public void Map_TaskBasicProperties()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var gtdTaskModel = gtdDataModel.Task![0];
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        AssertBasicTaskProperties(gtdTaskModel, taskAppTaskModel, gtdRemappedTaskModel);
    }

    [Fact]
    public void Map_TaskDates()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var gtdTaskModel = gtdDataModel.Task![0];
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        AssertTaskDates(gtdTaskModel, taskAppTaskModel);
    }

    [Fact]
    public void Map_TaskKeywords()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var gtdTaskModel = gtdDataModel.Task![0];

        AssertTaskKeywords(gtdTaskModel, taskAppDataModel!);
    }

    [Fact]
    public void Map_TaskKeywordsWithSameNames_ShouldMapCorrectly()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();
        gtdDataModel.Folder!.First().Title = "Test";
        gtdDataModel.Context!.First().Title = "@Test";
        gtdDataModel.Tag!.First().Title = "Test";

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var gtdTaskModel = gtdDataModel.Task![0];

        AssertTaskKeywords(gtdTaskModel, taskAppDataModel!);
    }

    [Fact]
    public void Map_TaskKeywordsMapping_ShouldNotDuplicateSymbols()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();
        gtdDataModel.Folder!.First().Title = "Test";
        gtdDataModel.Context!.First().Title = "@Test";
        gtdDataModel.Tag!.First().Title = "Test";

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var gtdTaskModel = gtdDataModel.Task![0];

        var keyWordMetaDataList = keyWordMapperService.GetKeyWordMetaDataIntermediateFormatDictionary(taskAppDataModel!, CurrentSettingsProvider).Values;
        Assert.Equal("@Test", GetFirstNameOfKeyWord(KeyWordType.Context));
        Assert.Equal("+Test", GetFirstNameOfKeyWord(KeyWordType.Folder));
        Assert.Equal("Test", keyWordMetaDataList.Where(t => t.KeyWordType == KeyWordType.Tag).First().Name);

        string GetFirstNameOfKeyWord(KeyWordType keyWordEnum)
        {
            return keyWordMetaDataList.FirstOrDefault(t => t.KeyWordType == keyWordEnum)!.Name;
        }
    }

    [Theory]
    [InlineData(Status.None, false, ToDoParticipationStatus.NeedsAction, null, null)]
    [InlineData(Status.NextAction, false, ToDoParticipationStatus.InProcess, "#NextAction", "Status-NextAction")]
    [InlineData(Status.Active, false, ToDoParticipationStatus.Accepted, "#Active", "Status-Active")]
    [InlineData(Status.Planning, false, ToDoParticipationStatus.InProcess, "#Planning", "Status-Planning")]
    [InlineData(Status.Delegated, false, ToDoParticipationStatus.Delegated, "#Delegated", "Status-Delegated")]
    [InlineData(Status.Waiting, false, ToDoParticipationStatus.NeedsAction, "#Waiting", "Status-Waiting")]
    [InlineData(Status.Hold, false, ToDoParticipationStatus.NeedsAction, "#Hold", "Status-Hold")]
    [InlineData(Status.Postponed, false, ToDoParticipationStatus.NeedsAction, "#Postponed", "Status-Postponed")]
    [InlineData(Status.Someday, false, ToDoParticipationStatus.Tentative, "#Someday", "Status-Someday")]
    [InlineData(Status.Canceled, false, ToDoParticipationStatus.Declined, null, null)]
    [InlineData(Status.Reference, false, ToDoParticipationStatus.InProcess, "#Reference", "Status-Reference")]
    public void Map_State_ShouldBeValid(Status status, bool isCompleted, string expectedStatus, string expectedCategory, string expectedMetaData)
    {
        var gtdDataModel = CreateGTDDataModelWithTask();
        var task = gtdDataModel.Task!.First();
        task.Status = status;
        task.Completed = isCompleted ? new LocalDateTime(2023, 02, 25, 10, 0, 0) : null;
        var taskAppDataModel = TestConverter.MapToIntermediateFormat(gtdDataModel);
        Assert.Equal(expectedStatus, taskAppDataModel.Todos.First().Status);

        var categories = taskAppDataModel.Todos.First().Categories;
        var properties = taskAppDataModel.Todos.First().Properties.ToDictionary(n => n.Name);

        if (expectedCategory == null)
            Assert.DoesNotContain(categories, c => c.StartsWith('#'));
        else
        {
            Assert.Single(categories, c => c == expectedCategory);
            Assert.True(properties.TryGetValue(IntermediateFormatPropertyNames.CategoryMetaData(expectedMetaData), out var prop));
            Assert.True(prop.Value is string existingMeta);
            var keyWordMetaData = ((string)prop.Value).KeyWordMetaDataFromString();
            Assert.Equal(KeyWordType.Status, keyWordMetaData!.Value.KeyWordType);
        }
    }

    [Fact]
    public void Map_TaskWithoutParent()
    {
        var gtdDataModel = CreateGTDDataModelWithTask();

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModelWithoutParent = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModelWithoutParent = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.IsType<Calendar>(taskAppTaskModelWithoutParent.Parent);
        Assert.Equal(0, gtdRemappedTaskModelWithoutParent.Parent);
    }

    [Fact]
    public void Map_TaskWithParent()
    {
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder(TestConstants.DefaultTaskId).WithParent(10), CreateGTDDataTaskModelBuilder(10)]);

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModelWithoutParent = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        var parentProp = taskAppTaskModel.Properties.FirstOrDefault(p =>
            string.Equals(p.Name, "RELATED-TO", StringComparison.OrdinalIgnoreCase)
            && (
                p.Parameters.Any(param => string.Equals(param.Name, "RELTYPE", StringComparison.OrdinalIgnoreCase) && string.Equals(param.Value, "PARENT", StringComparison.OrdinalIgnoreCase))
                || !p.Parameters.Any(param => string.Equals(param.Name, "RELTYPE", StringComparison.OrdinalIgnoreCase))
            )
        );
        Assert.NotNull(parentProp);

        Assert.Equal(IntermediateFormatUid.ToUid(IntermediateFormatUid.TaskPrefix, 10), parentProp.Value as string);
        Assert.Equal(10, gtdRemappedTaskModelWithoutParent.Parent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_TaskWithDueDate(bool hasTime)
    {
        var dueDate = hasTime ? new LocalDateTime(2023, 02, 20, 10, 0, 0) : new LocalDateTime(2023, 02, 20, 0, 0, 0);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithDueDate(dueDate)]);
        gtdDataModel.Task!.First().DueTimeSet = hasTime;

        var (_, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(dueDate, gtdRemappedTaskModel.DueDate);
        Assert.Equal(hasTime, gtdRemappedTaskModel.DueTimeSet);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_TaskWithDueDateModifier(bool isFloating)
    {
        var expectedModifier = isFloating ? DueDateModifier.OptionallyOn : DueDateModifier.DueBy;
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithFloating(isFloating)]);
        gtdDataModel.Task!.First().DueDateModifier = expectedModifier;

        var (_, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(isFloating, gtdRemappedTaskModel.Floating);
        Assert.Equal(expectedModifier, gtdRemappedTaskModel.DueDateModifier);
    }

    [Theory]
    [InlineData(ReminderTestCase.NoReminder, true, false, false)]
    [InlineData(ReminderTestCase.ImmediateReminder, true, false, true)]
    [InlineData(ReminderTestCase.ShortReminder, true, false, true)]
    [InlineData(ReminderTestCase.MediumReminder, true, false, true)]
    [InlineData(ReminderTestCase.LongReminder, true, false, true)]
    [InlineData(ReminderTestCase.AbsoluteReminder, true, true, false)]
    [InlineData(ReminderTestCase.OverLongReminder, true, true, false)]
    [InlineData(ReminderTestCase.SlightlyUnderLongReminder, false, false, true)]
    [InlineData(ReminderTestCase.SlightlyOverMediumReminder, false, false, true)]
    public void Map_TaskWithReminder(ReminderTestCase reminderCase, bool expectOriginalValue, bool unixDateTimeHasValue, bool durationHasValue)
    {
        var reminder = GetReminderValue(reminderCase);
        var dueDateInstant = Instant.FromUnixTimeMilliseconds(TestConstants.DefaultDueDateMilliseconds);
        var dueDate = dueDateInstant.GetLocalDateTime(CurrentDateTimeZone);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithDueDate(dueDate).WithReminder(reminder)]);

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(unixDateTimeHasValue, taskAppTaskModel.Alarms.FirstOrDefault()?.Trigger!.DateTime != null);
        Assert.Equal(durationHasValue, taskAppTaskModel.Alarms.FirstOrDefault()?.Trigger!.Duration != null);
        var expectedReminder = expectOriginalValue ? reminder : dueDateInstant.Plus(-NodaTime.Duration.FromMinutes(reminder)).ToUnixTimeMilliseconds();
        Assert.Equal(expectedReminder, gtdRemappedTaskModel.Reminder);
    }

    [Fact]
    public void Map_SlightlyOverLongReminder_ShouldThrowException()
    {
        var reminder = GetReminderValue(ReminderTestCase.SlightlyOverLongReminder);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithReminder(reminder)]);

        var exception = Assert.Throws<ArgumentException>(() => GetMappedInfo(gtdDataModel));
        Assert.Equal("Reminder must be a multiple of 1000", exception.Message);
    }

    [Fact]
    public void Map_TaskWithReminderWithDueDateBasedReminderWithoutDueDate_ShouldReturnMinusOne()
    {
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithDueDate(null).WithReminder(30000)]);

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.Null(taskAppTaskModel.Alarms.FirstOrDefault()?.Trigger!.DateTime);
        Assert.NotNull(taskAppTaskModel.Alarms.FirstOrDefault()?.Trigger!.Duration);

        Assert.Equal(-1, gtdRemappedTaskModel.Reminder);
    }

    /// <summary>
    /// An alarm is transported whether it has already passed or still lies ahead. It used to be
    /// dropped when it was in the future, which made the result depend on when the conversion ran.
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Map_TaskWithAlarm(int addMinutes)
    {
        var alarmInstant = clock.GetCurrentInstant().Plus(NodaTime.Duration.FromMinutes(addMinutes));
        var gtdDataModel = CreateGTDDataModelWithTask();
        gtdDataModel.Task!.First().Alarm = alarmInstant.InZone(CurrentDateTimeZone).LocalDateTime;

        var (_, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        Assert.True(gtdRemappedTaskModel.Alarm.HasValue);
        Assert.Equal(
            alarmInstant.ToUnixTimeMilliseconds(),
            gtdRemappedTaskModel.Alarm?.InZoneLeniently(CurrentDateTimeZone).ToInstant().ToUnixTimeMilliseconds()
        );
    }

    [Theory]
    [InlineData(RepeatTestCase.EveryDay, GTDRepeatFrom.FromDueDate, true, GTDRepeatFrom.FromDueDate, 1, FrequencyType.Daily, true)]
    [InlineData(RepeatTestCase.EveryTwoWeeks, GTDRepeatFrom.FromDueDate, true, GTDRepeatFrom.FromDueDate, 2, FrequencyType.Weekly, true)]
    [InlineData(RepeatTestCase.EveryThreeMonths, GTDRepeatFrom.FromDueDate, true, GTDRepeatFrom.FromDueDate, 3, FrequencyType.Monthly, true)]
    [InlineData(RepeatTestCase.EveryFourYears, GTDRepeatFrom.FromDueDate, true, GTDRepeatFrom.FromDueDate, 4, FrequencyType.Yearly, true)]
    [InlineData(RepeatTestCase.EveryDay, GTDRepeatFrom.FromCompletion, false, GTDRepeatFrom.FromCompletion, 1, FrequencyType.Daily, true)]
    [InlineData(RepeatTestCase.EveryDayLowerCase, GTDRepeatFrom.FromDueDate, true, GTDRepeatFrom.FromDueDate, 1, FrequencyType.Daily, true)]
    [InlineData(RepeatTestCase.NoRepeat, GTDRepeatFrom.FromDueDate, null, GTDRepeatFrom.FromDueDate, null, null, false)]
    // RepeatFrom is carried, so it survives even without a repetition - which is how 192 tasks in
    // the real backup look.
    [InlineData(RepeatTestCase.NoRepeat, GTDRepeatFrom.FromCompletion, null, GTDRepeatFrom.FromCompletion, null, null, false)]
    public void Map_Repeat(
        RepeatTestCase repeatCase,
        GTDRepeatFrom repeatFrom,
        bool? repeatFromDueDate,
        GTDRepeatFrom expectedRemappedRepeatFrom,
        int? expectedTaskAppInterval,
        FrequencyType? expectedTaskAppPeriod,
        bool expectTaskAppRepeatInfo
    )
    {
        var repeatInfoString = GetRepeatInfoString(repeatCase);
        var repeatNew = expectTaskAppRepeatInfo ? new GTDRepeatInfoModel(repeatInfoString!) : (GTDRepeatInfoModel?)null;
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, repeatFrom)]);

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;
        var taskAppRepeatInfo = taskAppTaskModel.RecurrenceRule;

        Assert.Equal(expectTaskAppRepeatInfo, taskAppRepeatInfo != null);
        var expectedStartDate = GetExpectedStartDate(repeatFromDueDate, taskAppTaskModel);
        Assert.Equal(expectedStartDate, taskAppTaskModel?.Start);
        Assert.Equal(expectedTaskAppInterval, taskAppRepeatInfo?.Interval);
        Assert.Equal(expectedTaskAppPeriod, taskAppRepeatInfo?.Frequency);
        Assert.Equal(expectedRemappedRepeatFrom, gtdRemappedTaskModel.RepeatFrom);
        Assert.Equal(repeatInfoString?.ToLowerInvariant(), gtdRemappedTaskModel.RepeatNew?.ToString().ToLowerInvariant());
    }

    [Fact]
    public void Map_RepeatFromDueDateWithoutDueDate_TestFallbackToCompletedDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromDueDate).WithoutDueDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.Completed.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromDueDateWithoutDueDateAndCompletedDate_TestFallbackToStartDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromDueDate).WithoutDueDate().WithoutCompletedDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.StartDate.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromDueDateWithoutDueDateAndCompletedDateAndStartDate_TestFallbackToCreated()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromDueDate).WithoutDueDate().WithoutCompletedDate().WithoutStartDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.Created.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromCompletionWithoutDueDate_UsesCompletedDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromCompletion).WithoutDueDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.Completed.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromCompletionWithoutCompletedDate_TestFallbackToDueDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromCompletion).WithoutCompletedDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.DueDate.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromCompletionWithoutCompletedDateAndDueDate_TestFallbackToStartDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromCompletion).WithoutCompletedDate().WithoutDueDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.StartDate.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_RepeatFromCompletionWithoutCompletedDateAndDueDateAndStartDate_TestFallbackToCreatedDate()
    {
        var repeatInfoString = GetRepeatInfoString(RepeatTestCase.EveryDay);
        var repeatNew = new GTDRepeatInfoModel(repeatInfoString!);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithRepeat(repeatNew, GTDRepeatFrom.FromCompletion).WithoutCompletedDate().WithoutDueDate().WithoutStartDate()]);
        var gtdTaskModel = gtdDataModel.Task!.First();

        var (taskAppDataModel, _) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(gtdTaskModel.Created.GetCalDateTime(CurrentDateTimeZone), taskAppTaskModel?.Start);
    }

    [Fact]
    public void Map_MultipleRecurrencesWithFalseAllowIncompleteMappingIfMoreThanOneItem_ThrowsException()
    {
        CurrentSettingsProvider.AllowIncompleteMappingIfMoreThanOneItem = false;

        var todo = Create.A.Todo().AddRecurrenceRule(new RecurrencePattern(FrequencyType.Daily, 5)).AddRecurrenceRule(new RecurrencePattern(FrequencyType.Weekly, 10)).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var exception = Assert.Throws<Exception>(() => TestConverter.MapFromIntermediateFormat(calendar));
        Assert.Equal("More than one RecurrenceRule. This is only allowed if AllowIncompleteMappingIfMoreThanOneItem is true.", exception.Message);
    }

    [Fact]
    public void Map_MultipleRecurrencesWithTrueAllowIncompleteMappingIfMoreThanOneItem_ConvertsTheFirst()
    {
        CurrentSettingsProvider.AllowIncompleteMappingIfMoreThanOneItem = true;

        var todo = Create.A.Todo().AddRecurrenceRule(new RecurrencePattern(FrequencyType.Daily, 5)).AddRecurrenceRule(new RecurrencePattern(FrequencyType.Weekly, 10)).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var gtdDataModel = TestConverter.MapFromIntermediateFormat(calendar);

        Assert.Equal(new GTDRepeatInfoModel(5, TaskConverter.Plugin.GTD.Model.Period.Day), Assert.Single(gtdDataModel.Task!).RepeatNew);
    }

    [Fact]
    public void Map_RepeatedProperty_DoesNotThrow()
    {
        var todo = Create.A.Todo().Build();
        todo.Properties.Add(new CalendarProperty("COMMENT", "a"));
        todo.Properties.Add(new CalendarProperty("COMMENT", "b"));
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var ex = Record.Exception(() => TestConverter.MapFromIntermediateFormat(calendar));
        Assert.Null(ex);
    }

    [Fact]
    public void Map_DateOnlyDue_StaysADateWithoutTime()
    {
        var todo = Create.A.Todo().Build();
        todo.Due = new CalDateTime(2026, 3, 1);
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var task = Assert.Single(TestConverter.MapFromIntermediateFormat(calendar).Task!);

        Assert.Equal(new LocalDateTime(2026, 3, 1, 0, 0), task.DueDate);
        Assert.False(task.DueTimeSet);
    }

    [Fact]
    public void Map_FloatingDue_IsReadInConfiguredZone()
    {
        var todo = Create.A.Todo().Build();
        todo.Due = new CalDateTime(2026, 3, 1, 9, 0, 0);
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var task = Assert.Single(TestConverter.MapFromIntermediateFormat(calendar).Task!);

        // Floating means wall time of the viewer, here TimeZoneId Europe/Vienna, not UTC.
        Assert.Equal(new LocalDateTime(2026, 3, 1, 9, 0), task.DueDate);
        Assert.True(task.DueTimeSet);
    }

    [Fact]
    public void Map_FloatingDueInDstGap_KeepsItsWallTime()
    {
        var todo = Create.A.Todo().Build();
        // 02:30 does not exist in Europe/Vienna on that day; the GTD field is a wall time anyway.
        todo.Due = new CalDateTime(2026, 3, 29, 2, 30, 0);
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var task = Assert.Single(TestConverter.MapFromIntermediateFormat(calendar).Task!);

        Assert.Equal(new LocalDateTime(2026, 3, 29, 2, 30), task.DueDate);
    }

    [Fact]
    public void Map_ReminderRelativeToDateOnlyDue_CountsFromMidnightInConfiguredZone()
    {
        // 17 minutes is no fixed GTD offset, so the reminder becomes an absolute time.
        var trigger = new Trigger { Duration = Ical.Net.DataTypes.Duration.FromMinutes(-17) };
        var todo = Create.A.Todo().AddAlarm(new Alarm { Trigger = trigger }).Build();
        todo.Due = new CalDateTime(2026, 3, 1);
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var task = Assert.Single(TestConverter.MapFromIntermediateFormat(calendar).Task!);

        // Midnight in Europe/Vienna is 23:00 UTC the day before.
        var expected = new DateTimeOffset(2026, 2, 28, 23, 0, 0, TimeSpan.Zero).AddMinutes(-17).ToUnixTimeMilliseconds();
        Assert.Equal(expected, task.Reminder);
    }

    [Fact]
    public void Map_FloatingHideUntil_IsReadInConfiguredZone()
    {
        var todo = Create.A.Todo().Build();
        todo.Properties.Add(new CalendarProperty(IntermediateFormatPropertyNames.HideUntil, "20260301T090000"));
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var task = Assert.Single(TestConverter.MapFromIntermediateFormat(calendar).Task!);

        Assert.Equal(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(), task.HideUntil);
    }

    private Todo TodoWithRelativeTrigger(string? related, bool writtenByConverter)
    {
        var trigger = new Trigger { Duration = Ical.Net.DataTypes.Duration.FromMinutes(-15) };
        if (related != null)
            trigger.Parameters.Set("RELATED", related);
        var todo = Create.A.Todo().AddAlarm(new Alarm { Trigger = trigger }).Build();
        todo.DtStart = new CalDateTime(new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc));
        todo.Due = new CalDateTime(new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc));
        if (writtenByConverter)
            todo.Properties.Add(new CalendarProperty(IntermediateFormatPropertyNames.Starred, "false"));
        return todo;
    }

    private long MapReminder(Todo todo) =>
        Assert.Single(TestConverter.MapFromIntermediateFormat(Create.A.Calendar().WithTask(todo).Build()).Task!).Reminder;

    private static readonly long FifteenMinutesBeforeStart = new DateTimeOffset(2026, 3, 1, 7, 45, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [Fact]
    public void Map_RelativeTriggerWithoutRelated_CountsFromStart() =>
        Assert.Equal(FifteenMinutesBeforeStart, MapReminder(TodoWithRelativeTrigger(null, writtenByConverter: false)));

    [Fact]
    public void Map_RelativeTriggerRelatedStart_CountsFromStartEvenInConverterFiles() =>
        Assert.Equal(FifteenMinutesBeforeStart, MapReminder(TodoWithRelativeTrigger("START", writtenByConverter: true)));

    [Fact]
    public void Map_RelativeTriggerRelatedEnd_IsTheFixedOffsetBeforeDue() =>
        Assert.Equal(15, MapReminder(TodoWithRelativeTrigger("END", writtenByConverter: false)));

    [Fact]
    public void Map_RelativeTriggerWithoutRelatedInOldConverterFile_CountsFromDue() =>
        Assert.Equal(15, MapReminder(TodoWithRelativeTrigger(null, writtenByConverter: true)));

    [Fact]
    public void Map_RelativeTriggerRelatedStartWithoutDtStart_FallsBackToDue()
    {
        var todo = TodoWithRelativeTrigger("START", writtenByConverter: false);
        todo.DtStart = null;

        Assert.Equal(15, MapReminder(todo));
    }

    [Fact]
    public void MapToIntermediateFormat_RelativeReminder_IsWrittenRelatedToDue()
    {
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithReminder(15)]);

        var (calendar, _) = GetMappedInfo(gtdDataModel);

        var trigger = Assert.Single(GetTodoById(calendar, TestConstants.DefaultTaskId)!.Alarms).Trigger!;
        Assert.Equal("END", trigger.Parameters.Get("RELATED"));
        // The serialized text is what a client reads; Ical.Net drops Trigger.Related there.
        var icsText = new CalendarSerializer().SerializeToString(calendar)!;
        Assert.Contains("TRIGGER;VALUE=DURATION;RELATED=END:-PT15M", icsText);
    }

    [Fact]
    public void Map_AbsoluteTriggerWithoutCarriedAlarm_BecomesAlarmInConfiguredZone()
    {
        // A foreign VTODO: only the VALARM trigger, no carried alarm property.
        var trigger = new Trigger { DateTime = new CalDateTime(new DateTime(2023, 2, 26, 9, 0, 0, DateTimeKind.Utc)) };
        var todo = Create.A.Todo().AddAlarm(new Alarm { Trigger = trigger }).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var gtdDataModel = TestConverter.MapFromIntermediateFormat(calendar);

        // 09:00 UTC is 10:00 in Europe/Vienna (TestSettingsProvider), whatever zone the machine is in.
        Assert.Equal(new LocalDateTime(2023, 2, 26, 10, 0), Assert.Single(gtdDataModel.Task!).Alarm);
    }

    [Fact]
    public void Map_MultipleAlarmsWithFalseAllowIncompleteMappingIfMoreThanOneItem_ThrowsException()
    {
        CurrentSettingsProvider.AllowIncompleteMappingIfMoreThanOneItem = false;

        var todo = Create.A.Todo().AddAlarm(new Alarm()).AddAlarm(new Alarm()).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var exception = Assert.Throws<AutoMapper.AutoMapperMappingException>(() => TestConverter.MapFromIntermediateFormat(calendar));
        Assert.Equal("More than one Alarm. This is only allowed if AllowIncompleteMappingIfMoreThanOneItem is true.", exception.InnerException!.Message);
    }

    [Fact]
    public void Map_MultipleAlarmsWithTrueAllowIncompleteMappingIfMoreThanOneItem_DoesNotThrow()
    {
        CurrentSettingsProvider.AllowIncompleteMappingIfMoreThanOneItem = true;

        var todo = Create.A.Todo().AddAlarm(new Alarm()).AddAlarm(new Alarm()).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var ex = Record.Exception(() => TestConverter.MapFromIntermediateFormat(calendar));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(HideTestCase.SixMonthsBeforeDue)]
    [InlineData(HideTestCase.GivenDate)]
    [InlineData(HideTestCase.DontHide)]
    public void Map_Hide(HideTestCase hideCase)
    {
        var (hideUntil, hide) = GetHideInfo(hideCase);
        var hideInMilliseconds = hideUntil.HasValue ? hideUntil.Value.ToUnixTimeMilliseconds() : 0;
        var dueDate = new LocalDateTime(2023, 02, 20, 10, 0, 0);
        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithDueDate(dueDate).WithHideUntil(hideInMilliseconds).WithHide(hide)]);

        var (taskAppDataModel, gtdDataMappedRemappedModel) = GetMappedInfo(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;
        var gtdRemappedTaskModel = GetTaskById(gtdDataMappedRemappedModel, TestConstants.DefaultTaskId)!;

        var taskAppTaskModelHideUntil = taskAppTaskModel.Properties.Get<CalDateTime>(IntermediateFormatPropertyNames.HideUntil);
        Assert.Equal(hideUntil, taskAppTaskModelHideUntil?.GetInstant(CurrentDateTimeZone));
        Assert.Equal(hideInMilliseconds, gtdRemappedTaskModel.HideUntil);
        Assert.Equal(hide, gtdRemappedTaskModel.Hide);
    }

    [Fact]
    public void Map_TodoFromIntermediateFormat_CategoryIsCorrectlyMapped()
    {
        var todo = Create.A.Todo().AddCategory("@home").AddCategory("+Ideen").AddCategory("Bestellen").Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var gtdDataModel = TestConverter.MapFromIntermediateFormat(calendar);
        Assert.Single(gtdDataModel.Tag!);
        Assert.Single(gtdDataModel.Folder!);
        Assert.Single(gtdDataModel.Context!);

        Assert.Equal("Bestellen", gtdDataModel.Tag?.First().Title);
        Assert.Equal("Ideen", gtdDataModel.Folder?.First().Title);
        Assert.Equal("@home", gtdDataModel.Context?.First().Title);
    }

    [Theory]
    [InlineData("#NextAction", TodoBuilder.StatusEnum.InProcess, true, Status.NextAction)]
    [InlineData("#Active", TodoBuilder.StatusEnum.InProcess, true, Status.Active)]
    [InlineData("#Planning", TodoBuilder.StatusEnum.InProcess, true, Status.Planning)]
    [InlineData("#Delegated", TodoBuilder.StatusEnum.InProcess, true, Status.Delegated)]
    [InlineData("#Waiting", TodoBuilder.StatusEnum.InProcess, true, Status.Waiting)]
    [InlineData("#Hold", TodoBuilder.StatusEnum.InProcess, true, Status.Hold)]
    [InlineData("#Postponed", TodoBuilder.StatusEnum.InProcess, true, Status.Postponed)]
    [InlineData("#Someday", TodoBuilder.StatusEnum.InProcess, true, Status.Someday)]
    [InlineData("#Reference", TodoBuilder.StatusEnum.InProcess, true, Status.Reference)]
    [InlineData("#Hello", TodoBuilder.StatusEnum.InProcess, false, Status.NextAction)]
    [InlineData("#Hello", TodoBuilder.StatusEnum.NeedsAction, false, Status.Waiting)]
    [InlineData("#Hello", TodoBuilder.StatusEnum.Cancelled, false, Status.Canceled)]
    public void Map_TodoFromIntermediateFormat_StatusIsCorrectlyMappedFromStatusTag(string statusTag, TodoBuilder.StatusEnum todoStatus, bool isKnownState, Status expectedStatus)
    {
        var todo = Create.A.Todo().AddCategory(statusTag).WithStatus(todoStatus).Build();
        var calendar = Create.A.Calendar().WithTask(todo).Build();

        var gtdDataModel = TestConverter.MapFromIntermediateFormat(calendar);

        Assert.Equal(expectedStatus, gtdDataModel.Task?.First().Status);
        if (isKnownState)
        {
            Assert.False(gtdDataModel.Tag?.Any(t => t.Title == statusTag));
        }
        else
        {
            var currentTag = gtdDataModel.Tag!.Single(t => t.Title == statusTag);
            Assert.NotNull(currentTag);
            Assert.True(gtdDataModel.Task?.First().Tag.Contains(currentTag.Id));
        }
    }

    [Fact]
    public void Map_TaskWithFixedAlarm_TriggerIsDateTime()
    {
        var reminder = 1608541200000;

        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithReminder(reminder)]);
        var taskAppDataModel = TestConverter.MapToIntermediateFormat(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(typeof(CalDateTime), taskAppTaskModel.Alarms.First().Trigger!.GetValueType());
    }

    [Fact]
    public void Map_TaskWithRelativeAlarm_TriggerIsDuration()
    {
        var reminder = 1000;

        var gtdDataModel = CreateGTDDataModelWithTask([CreateGTDDataTaskModelBuilder().WithReminder(reminder)]);
        var taskAppDataModel = TestConverter.MapToIntermediateFormat(gtdDataModel);
        var taskAppTaskModel = GetTodoById(taskAppDataModel, TestConstants.DefaultTaskId)!;

        Assert.Equal(typeof(Ical.Net.DataTypes.Duration), taskAppTaskModel.Alarms.First().Trigger!.GetValueType());
    }

    private static void AssertBasicTaskProperties(GTDTaskModel gtdTaskModel, Todo taskAppTaskModel, GTDTaskModel gtdRemappedTaskModel)
    {
        Assert.Equal(IntermediateFormatUid.ToUid(gtdTaskModel), taskAppTaskModel.Uid);
        Assert.IsType<Calendar>(taskAppTaskModel.Parent);
        Assert.Equal(gtdTaskModel.Title, taskAppTaskModel.Summary);
        var expectedStatus = gtdTaskModel.MapStatus(gtdTaskModel.Completed != null);
        Assert.Equal(expectedStatus, taskAppTaskModel.Status);
        Assert.True(bool.TryParse(taskAppTaskModel.Properties.Get<string>(IntermediateFormatPropertyNames.Starred), out var starred));
        Assert.Equal(gtdTaskModel.Starred, starred);
        Assert.Equal(gtdTaskModel.Priority.MapPriority(), taskAppTaskModel.Priority);
        Assert.Equal(gtdTaskModel.Note, taskAppTaskModel.Description?.GetStringArray());
        Assert.True(bool.TryParse(taskAppTaskModel.Properties.Get<string>(IntermediateFormatPropertyNames.DueFloat), out var floating));
        Assert.Equal(gtdTaskModel.Floating, floating);
        Assert.Equivalent(gtdTaskModel, gtdRemappedTaskModel);
    }

    private void AssertTaskDates(GTDTaskModel gtdTaskModel, Todo taskAppTaskModel)
    {
        Assert.Equal(gtdTaskModel.Created, taskAppTaskModel.Created!.GetLocalDateTime(CurrentDateTimeZone));
        Assert.Equal(gtdTaskModel.Modified, taskAppTaskModel.LastModified!.GetLocalDateTime(CurrentDateTimeZone));
        Assert.Equal(gtdTaskModel.DueDate, taskAppTaskModel.Due!.GetLocalDateTime(CurrentDateTimeZone));
        Assert.Equal(gtdTaskModel.Completed, taskAppTaskModel.Completed!.GetLocalDateTime(CurrentDateTimeZone));
        var hideUntil = taskAppTaskModel.Properties.Get<CalDateTime>(IntermediateFormatPropertyNames.HideUntil);
        Assert.NotNull(hideUntil);
        Assert.Equal(gtdTaskModel.HideUntil, hideUntil.GetInstant(CurrentDateTimeZone).ToUnixTimeMilliseconds());
    }

    private void AssertTaskKeywords(GTDTaskModel gtdTaskModel, Calendar taskAppDataModel)
    {
        var keyWordMetaDataList = keyWordMapperService.GetKeyWordMetaDataIntermediateFormatDictionary(taskAppDataModel!, CurrentSettingsProvider).Values;
        Assert.Equal(gtdTaskModel.Context, GetFirstIdOfKeyWord(KeyWordType.Context));
        Assert.Equal(gtdTaskModel.Folder, GetFirstIdOfKeyWord(KeyWordType.Folder));
        Assert.Equal(gtdTaskModel.Tag.Select(t => t), keyWordMetaDataList.Where(t => t.KeyWordType == KeyWordType.Tag).Select(t => t.Id));

        int GetFirstIdOfKeyWord(KeyWordType keyWordEnum)
        {
            return keyWordMetaDataList.FirstOrDefault(t => t.KeyWordType == keyWordEnum)!.Id;
        }
    }

    private (Instant? hideUntil, Hide hide) GetHideInfo(HideTestCase hideCase)
    {
        return hideCase switch
        {
            HideTestCase.SixMonthsBeforeDue => (new LocalDateTime(2022, 08, 20, 10, 0, 0).InZoneLeniently(CurrentDateTimeZone).ToInstant(), Hide.SixMonthsBeforeDue),
            HideTestCase.GivenDate => (new LocalDateTime(2022, 05, 10, 10, 0, 0).InZoneLeniently(CurrentDateTimeZone).ToInstant(), Hide.GivenDate),
            HideTestCase.DontHide => (null, Hide.DontHide),
            _ => throw new ArgumentOutOfRangeException(nameof(hideCase), hideCase, null),
        };
    }

    private static long GetReminderValue(ReminderTestCase reminderCase)
    {
        return reminderCase switch
        {
            ReminderTestCase.NoReminder => -1,
            ReminderTestCase.ImmediateReminder => 0,
            ReminderTestCase.ShortReminder => 180,
            ReminderTestCase.MediumReminder => 1080,
            ReminderTestCase.LongReminder => 43200,
            ReminderTestCase.AbsoluteReminder => TestConstants.DefaultDueDateMilliseconds,
            ReminderTestCase.SlightlyOverLongReminder => 43201,
            ReminderTestCase.OverLongReminder => 44000,
            ReminderTestCase.SlightlyUnderLongReminder => 43199,
            ReminderTestCase.SlightlyOverMediumReminder => 1081,
            _ => throw new ArgumentOutOfRangeException(nameof(reminderCase), reminderCase, null),
        };
    }

    private static string? GetRepeatInfoString(RepeatTestCase repeatCase)
    {
        return repeatCase switch
        {
            RepeatTestCase.EveryDay => "Every 1 day",
            RepeatTestCase.EveryDayLowerCase => "every 1 day",
            RepeatTestCase.EveryTwoWeeks => "Every 2 weeks",
            RepeatTestCase.EveryThreeMonths => "Every 3 months",
            RepeatTestCase.EveryFourYears => "Every 4 years",
            RepeatTestCase.NoRepeat => null,
            _ => throw new ArgumentOutOfRangeException(nameof(repeatCase), repeatCase, null),
        };
    }

    private static CalDateTime? GetExpectedStartDate(bool? repeatFromDueDate, Todo? taskAppTaskModel)
    {
        if (repeatFromDueDate == null)
            return taskAppTaskModel?.Start;

        return repeatFromDueDate.Value ? taskAppTaskModel?.Due : taskAppTaskModel?.Completed;
    }

    private static GTDDataModel CreateGTDDataModelWithTask(List<GTDTaskModelBuilder>? taskList = null)
    {
        taskList ??= [CreateGTDDataTaskModelBuilder()];

        return Create
            .A.GTDDataModel()
            .AddFolder(TestConstants.DefaultFolderId)
            .AddContext(TestConstants.DefaultContextId)
            .AddTag(TestConstants.DefaultTagId)
            .AddTag(8)
            .AddTaskList(() => taskList.Select(t => t.Build()).ToList())
            .Build();
    }

    private static GTDTaskModelBuilder CreateGTDDataTaskModelBuilder(int? taskId = null)
    {
        return Create
            .A.GTDTaskModel(taskId ?? TestConstants.DefaultTaskId)
            .WithFolder(TestConstants.DefaultFolderId)
            .WithContext(TestConstants.DefaultContextId)
            .WithTags([TestConstants.DefaultTagId, 8]);
    }

    private static Todo? GetTodoById(Calendar? calendar, int taskId)
    {
        if (calendar == null)
            return null;

        return FindTodoById(calendar, IntermediateFormatUid.ToUid(IntermediateFormatUid.TaskPrefix, taskId));

        static Todo? FindTodoById(ICalendarObject calendarobject, string todoId)
        {
            foreach (var calendarItem in calendarobject.Children)
            {
                if (calendarItem is Todo todo && todo.Uid == todoId)
                    return todo;
                else
                {
                    var innerTodo = FindTodoById(calendarItem, todoId);
                    if (innerTodo != null)
                        return innerTodo;
                }
            }
            return null;
        }
    }

    private static GTDTaskModel? GetTaskById(GTDDataModel? dataModel, int taskId)
    {
        if (dataModel?.Task == null)
            return null;

        foreach (var task in dataModel.Task)
        {
            if (task.Id == taskId)
                return task;
        }
        return null;
    }
}
