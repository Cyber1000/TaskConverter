using TaskConverter.Plugin.Base.ConversionHelper;
using Ical.Net;
using Ical.Net.Serialization;
using NodaTime;
using TaskConverter.Plugin.Base;
using TaskConverter.Plugin.GTD.Model;
using TaskConverter.Plugin.GTD.Tests.Utils;
using TaskConverter.Plugin.GTD.TodoModel;

namespace TaskConverter.Plugin.GTD.Tests.MappingTests;

/// <summary>
/// Roundtrips that pass through real iCalendar text. The mapping-only tests cannot cover
/// these: ical.net uppercases property names when parsing, so anything looked up by a
/// mixed-case property name behaves differently once text is involved.
/// </summary>
public class TextRoundtripTests(IConversionService<GTDDataModel> testConverter, IClock clock) : BaseMappingTests(testConverter, clock)
{
    [Fact]
    public void MapThroughText_EscapesCommasSoAConformingParserKeepsTheWholeValue()
    {
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddFolder(TestConstants.DefaultFolderId)
            .AddTaskList(() =>
                [Create.A.GTDTaskModel(TestConstants.DefaultTaskId).WithFolder(TestConstants.DefaultFolderId).Build()]
            )
            .Build();

        var icsText = new CalendarSerializer().SerializeToString(TestConverter.MapToIntermediateFormat(gtdDataModel))!;
        var metaDataLine = UnfoldedLines(icsText).First(line => line.StartsWith("X-DGT-CATEGORY-", StringComparison.OrdinalIgnoreCase));

        // RFC 5545 reads "\\," as an escaped backslash followed by a value separator, so a
        // conforming parser - Radicale, and every CalDAV client behind it - cuts the metadata
        // off at the first comma. Measured: a 1706 byte entry came back as 859.
        Assert.DoesNotContain(@"\\,", metaDataLine);
        Assert.Contains(@"\,", metaDataLine);
    }

    [Fact]
    public void MapThroughText_KeepsKeyWordMetaData()
    {
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddFolder(TestConstants.DefaultFolderId)
            .AddContext(TestConstants.DefaultContextId)
            .AddTag(TestConstants.DefaultTagId)
            .AddTaskList(() =>
                [
                    Create
                        .A.GTDTaskModel(TestConstants.DefaultTaskId)
                        .WithFolder(TestConstants.DefaultFolderId)
                        .WithContext(TestConstants.DefaultContextId)
                        .WithTags([TestConstants.DefaultTagId])
                        .Build(),
                ]
            )
            .Build();

        var (_, remapped) = GetMappedInfoThroughText(gtdDataModel);

        var originalFolder = gtdDataModel.Folder!.Single();
        var remappedFolder = Assert.Single(remapped!.Folder!);
        Assert.Equal(originalFolder.Id, remappedFolder.Id);
        Assert.Equal(originalFolder.Color, remappedFolder.Color);
        Assert.Equal(originalFolder.Created, remappedFolder.Created);
        Assert.Equal(originalFolder.Modified, remappedFolder.Modified);
        Assert.Equal(originalFolder.Visible, remappedFolder.Visible);

        var originalTag = gtdDataModel.Tag!.Single();
        var remappedTag = Assert.Single(remapped.Tag!);
        Assert.Equal(originalTag.Id, remappedTag.Id);
        Assert.Equal(originalTag.Color, remappedTag.Color);
    }

    [Theory]
    [InlineData("Alpha1", "Alpha 1")]
    [InlineData("home", "Home")]
    public void MapThroughText_TagsWhosePropertyNamesCollide_KeepTheirOwnMetaData(string firstTitle, string secondTitle)
    {
        // Both names become the same X-DGT-CATEGORY-* property name (sanitized, case insensitive).
        const int secondTagId = 900;
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddTag(TestConstants.DefaultTagId, firstTitle)
            .AddTag(secondTagId, secondTitle)
            .AddTaskList(() =>
                [Create.A.GTDTaskModel(TestConstants.DefaultTaskId).WithTags([TestConstants.DefaultTagId, secondTagId]).Build()]
            )
            .Build();

        var (_, remapped) = GetMappedInfoThroughText(gtdDataModel);

        Assert.Equal([TestConstants.DefaultTagId, secondTagId], remapped!.Tag!.Select(t => t.Id).Order());
        Assert.Equal([TestConstants.DefaultTagId, secondTagId], Assert.Single(remapped.Task!).Tag.Order());
    }

    [Fact]
    public void MapThroughText_CollidingMetaDataMatchingNoCategory_FallsBackToHashIds()
    {
        const int secondTagId = 900;
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddTag(TestConstants.DefaultTagId, "home")
            .AddTag(secondTagId, "Home")
            .AddTaskList(() =>
                [Create.A.GTDTaskModel(TestConstants.DefaultTaskId).WithTags([TestConstants.DefaultTagId, secondTagId]).Build()]
            )
            .Build();
        var icsText = string.Join("\r\n", UnfoldedLines(new CalendarSerializer().SerializeToString(TestConverter.MapToIntermediateFormat(gtdDataModel))!))
            .Replace("\"Name\":\"home\"", "\"Name\":\"renamed1\"")
            .Replace("\"Name\":\"Home\"", "\"Name\":\"renamed2\"");

        var remapped = TestConverter.MapFromIntermediateFormat(Calendar.Load(icsText)!);

        // Neither stored entry belongs to either category, so neither may borrow one.
        Assert.Equal(new[] { "home".ToIntWithHashFallback(), "Home".ToIntWithHashFallback() }.Order(), remapped.Tag!.Select(t => t.Id).Order());
    }

    [Fact]
    public void MapThroughText_SingleMetaDataClaimedByAnotherCategory_IsNotBorrowed()
    {
        const int secondTagId = 900;
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddTag(TestConstants.DefaultTagId, "home")
            .AddTag(secondTagId, "Home")
            .AddTaskList(() =>
                [Create.A.GTDTaskModel(TestConstants.DefaultTaskId).WithTags([TestConstants.DefaultTagId, secondTagId]).Build()]
            )
            .Build();
        // As if another client had dropped the entry of "Home".
        var lines = UnfoldedLines(new CalendarSerializer().SerializeToString(TestConverter.MapToIntermediateFormat(gtdDataModel))!)
            .Where(line => !(line.StartsWith("X-DGT-CATEGORY-", StringComparison.OrdinalIgnoreCase) && line.Contains("\"Name\":\"Home\"")));

        var remapped = TestConverter.MapFromIntermediateFormat(Calendar.Load(string.Join("\r\n", lines))!);

        Assert.Equal(new[] { TestConstants.DefaultTagId, "Home".ToIntWithHashFallback() }.Order(), remapped.Tag!.Select(t => t.Id).Order());
    }

    [Fact]
    public void MapThroughText_KeepsTaskKeyWordAssignment()
    {
        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddFolder(TestConstants.DefaultFolderId)
            .AddContext(TestConstants.DefaultContextId)
            .AddTag(TestConstants.DefaultTagId)
            .AddTaskList(() =>
                [
                    Create
                        .A.GTDTaskModel(TestConstants.DefaultTaskId)
                        .WithFolder(TestConstants.DefaultFolderId)
                        .WithContext(TestConstants.DefaultContextId)
                        .WithTags([TestConstants.DefaultTagId])
                        .Build(),
                ]
            )
            .Build();

        var (_, remapped) = GetMappedInfoThroughText(gtdDataModel);

        var remappedTask = Assert.Single(remapped!.Task!);
        Assert.Equal(TestConstants.DefaultFolderId, remappedTask.Folder);
        Assert.Equal(TestConstants.DefaultContextId, remappedTask.Context);
        Assert.Equal([TestConstants.DefaultTagId], remappedTask.Tag);
    }

    /// <summary>
    /// A folder and a tag may carry the same title. With an empty GTD folder symbol - which is
    /// what App.config ships - both end up with the same keyword name, so the name alone must
    /// not be used as an identity.
    /// </summary>
    [Fact]
    public void MapThroughText_FolderAndTagWithSameTitle()
    {
        CurrentSettingsProvider.SetGTDFormatSymbol(KeyWordType.Folder, "");
        const string sharedTitle = "Ideas";

        var gtdDataModel = Create
            .A.GTDDataModel()
            .AddFolder(TestConstants.DefaultFolderId, sharedTitle)
            .AddTag(TestConstants.DefaultTagId, sharedTitle)
            .AddTaskList(() =>
                [
                    Create.A.GTDTaskModel(TestConstants.DefaultTaskId).WithFolder(TestConstants.DefaultFolderId).Build(),
                    Create.A.GTDTaskModel(TestConstants.DefaultTaskId + 1).WithTags([TestConstants.DefaultTagId]).Build(),
                ]
            )
            .Build();

        var (_, remapped) = GetMappedInfoThroughText(gtdDataModel);

        Assert.Equal(sharedTitle, Assert.Single(remapped!.Folder!).Title);
        Assert.Equal(sharedTitle, Assert.Single(remapped.Tag!).Title);
    }
    /// <summary>
    /// iCalendar folds long lines by continuing them with a leading space. Property values have
    /// to be put back together before anything can be asserted about their escaping.
    /// </summary>
    private static IEnumerable<string> UnfoldedLines(string icsText) =>
        icsText.Replace("\r\n", "\n").Replace("\n ", "").Replace("\n\t", "").Split('\n');

}
