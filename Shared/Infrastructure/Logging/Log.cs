using Shared.Infrastructure.Events;

namespace Shared.Infrastructure.Logging;

/// <summary>
/// 日志入口：调用线程只构造消息并入队，后台线程负责写入
/// {AppBase}\Logs\{yyyyMMdd}\{Category ?? LogLevel}\{FileName ?? App}.log；
/// 同时通过事件聚合器广播，界面可订阅实时显示。未配置前静默丢弃，不影响业务流程。
/// </summary>
public static class Log
{
    /// <summary>保护配置状态的同步锁。</summary>
    private static readonly object Sync = new();

    /// <summary>用于广播日志的事件聚合器；未配置时为空。</summary>
    private static IEventAggregator? _eventAggregator;

    /// <summary>后台落盘写入器；未配置时为空。</summary>
    private static LogFileWriter? _writer;

    /// <summary>配置日志系统，应用启动时调用一次。</summary>
    /// <param name="eventAggregator">事件聚合器，用于实时广播日志消息。</param>
    public static void Configure(IEventAggregator eventAggregator)
    {
        if (eventAggregator is null)
        {
            throw new ArgumentNullException(nameof(eventAggregator));
        }

        lock (Sync)
        {
            _eventAggregator = eventAggregator;
            _writer ??= LogFileWriter.Start();
        }
    }

    /// <summary>记录调试日志。</summary>
    /// <param name="category">日志分类，作为落盘文件夹名；为空时使用级别名称。</param>
    /// <param name="fileName">日志文件名（不含扩展名）；为空时使用 App。</param>
    /// <param name="message">日志内容，允许为任意对象。</param>
    public static void Debug(string? category, string? fileName, object? message)
    {
        Write(LogLevel.Debug, category, fileName, message);
    }

    /// <summary>记录普通运行日志。</summary>
    /// <param name="category">日志分类，作为落盘文件夹名；为空时使用级别名称。</param>
    /// <param name="fileName">日志文件名（不含扩展名）；为空时使用 App。</param>
    /// <param name="message">日志内容，允许为任意对象。</param>
    public static void Info(string? category, string? fileName, object? message)
    {
        Write(LogLevel.Info, category, fileName, message);
    }

    /// <summary>记录警告日志。</summary>
    /// <param name="category">日志分类，作为落盘文件夹名；为空时使用级别名称。</param>
    /// <param name="fileName">日志文件名（不含扩展名）；为空时使用 App。</param>
    /// <param name="message">日志内容，允许为任意对象。</param>
    public static void Warning(string? category, string? fileName, object? message)
    {
        Write(LogLevel.Warning, category, fileName, message);
    }

    /// <summary>记录错误日志。</summary>
    /// <param name="category">日志分类，作为落盘文件夹名；为空时使用级别名称。</param>
    /// <param name="fileName">日志文件名（不含扩展名）；为空时使用 App。</param>
    /// <param name="message">日志内容，允许为任意对象。</param>
    public static void Error(string? category, string? fileName, object? message)
    {
        Write(LogLevel.Error, category, fileName, message);
    }

    /// <summary>写完队列中剩余日志并停止后台写入；应用退出时调用。</summary>
    /// <returns>剩余日志写入完成的任务。</returns>
    public static Task ShutdownAsync()
    {
        LogFileWriter? writer;
        lock (Sync)
        {
            writer = _writer;
            _writer = null;
            _eventAggregator = null;
        }

        return writer?.ShutdownAsync() ?? Task.CompletedTask;
    }

    /// <summary>构造消息并通过事件聚合器广播、放入落盘队列；未配置时静默丢弃。</summary>
    /// <param name="level">日志级别。</param>
    /// <param name="category">日志分类。</param>
    /// <param name="fileName">日志文件名。</param>
    /// <param name="message">日志内容。</param>
    private static void Write(LogLevel level, string? category, string? fileName, object? message)
    {
        IEventAggregator? eventAggregator;
        LogFileWriter? writer;
        lock (Sync)
        {
            eventAggregator = _eventAggregator;
            writer = _writer;
        }

        if (eventAggregator is null || writer is null)
        {
            return;
        }

        LogMessage logMessage = new(level, category, fileName, message);
        eventAggregator.GetEvent<LogEvent>().Publish(logMessage);
        writer.Enqueue(logMessage);
    }
}
