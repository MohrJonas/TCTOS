using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace TCTOS.Common;

public static class LoggingSetup
{
    public static ILoggerFactory CreateConsoleLoggerFactory(LogLevel minimumLevel, LoggerColorBehavior colorBehavior)
    {
        return LoggerFactory.Create(configure =>
        {
            configure.SetMinimumLevel(minimumLevel);
            configure.AddSimpleConsole(options =>
            {
                options.IncludeScopes = true;
                options.SingleLine = false;
                options.ColorBehavior = colorBehavior;
            });
        });
    }

    public static ILoggerFactory CreateSystemdLoggerFactory(LogLevel minimumLevel)
    {
        return LoggerFactory.Create(configure =>
        {
            configure.SetMinimumLevel(minimumLevel);
            configure.AddSystemdConsole(options => options.IncludeScopes = true);
        });
    }
}
