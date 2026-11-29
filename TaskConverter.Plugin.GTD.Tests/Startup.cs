using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using TaskConverter.Plugin.Base;
using TaskConverter.Plugin.GTD.Conversion;
using TaskConverter.Plugin.GTD.Model;
using TaskConverter.Plugin.GTD.Tests.Utils;

namespace TaskConverter.Plugin.GTD.Tests;

public class Startup
{
    public static void ConfigureServices(IServiceCollection services)
    {
        // CI runs in UTC, where reading a time as machine-local shifts nothing. A machine zone far
        // from UTC (and from the Europe/Vienna of TestSettingsProvider) makes such a leak fail
        // everywhere, not only on the machines that happen to sit in another zone. Unix only; on
        // Windows the local zone comes from the system and TZ is ignored.
        Environment.SetEnvironmentVariable("TZ", "America/St_Johns");
        TimeZoneInfo.ClearCachedData();

        services.AddTransient<IClock, ConverterClock>();
        services.AddTransient<IConversionService<GTDDataModel>, ConversionService>();
        services.AddTransient<ISettingsProvider, TestSettingsProvider>();
        services.AddTransient<IFileSystem, MockFileSystem>();
        services.AddTransient<IKeyWordMapperService, KeyWordMapperService>();
    }
}
