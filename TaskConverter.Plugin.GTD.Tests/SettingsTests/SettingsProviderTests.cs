using TaskConverter.Commons;
using TaskConverter.Plugin.Base;

namespace TaskConverter.Plugin.GTD.Tests.SettingsTests;

public class SettingsProviderTests
{
    private sealed class FixedAppSettings(string? timeZoneId) : IConversionAppSettings
    {
        public T GetAppSetting<T>(string key, T? defaultValue = default) =>
            key == "TimeZoneId" && timeZoneId != null ? (T)(object)timeZoneId : defaultValue!;
    }

    [Fact]
    public void CurrentDateTimeZone_KnownId_IsThatZone()
    {
        var settingsProvider = new SettingsProvider(new FixedAppSettings("Europe/Vienna"), "GTD");

        Assert.Equal("Europe/Vienna", settingsProvider.CurrentDateTimeZone.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Europe/Viena")]
    public void CurrentDateTimeZone_MissingOrUnknownId_ThrowsInsteadOfUsingTheMachineZone(string? timeZoneId)
    {
        var settingsProvider = new SettingsProvider(new FixedAppSettings(timeZoneId), "GTD");

        var exception = Assert.Throws<Exception>(() => settingsProvider.CurrentDateTimeZone);
        Assert.Contains("TimeZoneId", exception.Message);
    }
}
