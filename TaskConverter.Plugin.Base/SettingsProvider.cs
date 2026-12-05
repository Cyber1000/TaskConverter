using NodaTime;
using TaskConverter.Commons;

namespace TaskConverter.Plugin.Base;

public class SettingsProvider(IConversionAppSettings conversionAppSettings, string pluginName) : ISettingsProvider
{
    private readonly IConversionAppSettings ConversionAppSettings = conversionAppSettings ?? throw new Exception("Plugin must not be null");

    // No fallback to the machine's zone: the same input has to convert the same way on every machine.
    public DateTimeZone CurrentDateTimeZone
    {
        get
        {
            var timeZoneId = ConversionAppSettings.GetAppSetting("TimeZoneId", "");
            return DateTimeZoneProviders.Tzdb.GetZoneOrNull(timeZoneId ?? "")
                ?? throw new Exception($"Setting TimeZoneId '{timeZoneId}' is missing or not a tz database zone (for example Europe/Vienna).");
        }
    }

    public T GetPluginSpecificSetting<T>(string settingName, T? defaultValue = default)
    {
        return ConversionAppSettings.GetAppSetting($"{pluginName}.{settingName}", defaultValue);
    }
}
