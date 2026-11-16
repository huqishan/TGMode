using System.Text;
using System.Threading.Channels;

namespace Shared.Infrastructure.Logging;

/// <summary>
/// 日志文件写入器：内存队列 + 单个后台消费循环，调用线程只入队、不做磁盘操作。
/// 落盘路径为 {AppBase}\Logs\{yyyyMMdd}\{Category ?? LogLevel}\{FileName ?? App}.log，日期在写入时计算，跨天自动切换目录。
/// </summary>
internal sealed class LogFileWriter
{
    /// <summary>日志根目录，固定在应用基目录下的 Logs。</summary>
    private static readonly string LogsRoot = Path.Combine(AppContext.BaseDirectory, "Logs");

    /// <summary>日志队列：多生产者、单消费者，保证写入顺序与调用顺序一致。</summary>
    private readonly Channel<LogMessage> _queue = Channel.CreateUnbounded<LogMessage>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    /// <summary>后台消费任务。</summary>
    private readonly Task _consumeTask;

    private LogFileWriter()
    {
        _consumeTask = Task.Run(ConsumeAsync);
    }

    /// <summary>创建写入器并启动后台消费循环。</summary>
    /// <returns>可接收日志的写入器实例。</returns>
    public static LogFileWriter Start()
    {
        return new LogFileWriter();
    }

    /// <summary>将一条日志放入队列，立即返回。</summary>
    /// <param name="message">待写入的日志消息。</param>
    public void Enqueue(LogMessage message)
    {
        _queue.Writer.TryWrite(message);
    }

    /// <summary>写完队列中剩余日志并停止后台写入。</summary>
    /// <returns>消费循环结束的任务。</returns>
    public async Task ShutdownAsync()
    {
        _queue.Writer.TryComplete();
        await _consumeTask.ConfigureAwait(false);
    }

    /// <summary>后台消费循环：逐条取出并写入文件。</summary>
    private async Task ConsumeAsync()
    {
        await foreach (LogMessage message in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                WriteToFile(message);
            }
            catch
            {
                // 单条写入失败（磁盘占用、权限不足等）不能中断后续日志的写入。
            }
        }
    }

    /// <summary>把单条日志追加到对应分类与文件名的日志文件中，目录不存在时自动创建。</summary>
    /// <param name="message">待写入的日志消息。</param>
    private static void WriteToFile(LogMessage message)
    {
        string directory = Path.Combine(LogsRoot, message.Time.ToString("yyyyMMdd"), message.FolderName);
        Directory.CreateDirectory(directory);

        string path = Path.Combine(directory, $"{message.FileStem}.log");
        string line = $"{message.Time:HH:mm:ss} [{message.Level}] {FormatMessage(message)}";
        File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
    }

    /// <summary>格式化日志内容：异常对象展开为“类型名：消息 @ 堆栈首行”，其余取文本表示。</summary>
    /// <param name="message">待格式化的日志消息。</param>
    /// <returns>单行日志内容。</returns>
    private static string FormatMessage(LogMessage message)
    {
        if (message.Message is not Exception exception)
        {
            return message.DisplayText;
        }

        string? firstStackLine = exception.StackTrace?
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        return firstStackLine is null
            ? $"{exception.GetType().Name}: {exception.Message}"
            : $"{exception.GetType().Name}: {exception.Message} @ {firstStackLine}";
    }
}
