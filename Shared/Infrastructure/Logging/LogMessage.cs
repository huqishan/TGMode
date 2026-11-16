namespace Shared.Infrastructure.Logging;

/// <summary>
/// 一条日志消息：级别、分类、文件名与内容。
/// 时间由消息创建时刻自动填写，落盘路径为 {AppBase}\Logs\{yyyyMMdd}\{Category ?? LogLevel}\{FileName ?? App}.log。
/// </summary>
/// <param name="Level">日志级别。</param>
/// <param name="Category">日志分类，作为落盘文件夹名；为空时使用级别名称。</param>
/// <param name="FileName">日志文件名（不含扩展名）；为空时使用 App。</param>
/// <param name="Message">日志内容，允许为任意对象，显示时取其文本表示。</param>
public sealed record LogMessage(LogLevel Level, string? Category, string? FileName, object? Message)
{
    /// <summary>获取消息创建时间。</summary>
    public DateTime Time { get; } = DateTime.Now;

    /// <summary>获取落盘文件夹名：分类为空时回退到级别名称。</summary>
    public string FolderName => string.IsNullOrWhiteSpace(Category) ? Level.ToString() : Category.Trim();

    /// <summary>获取落盘文件名（不含扩展名）：为空时回退到 App。</summary>
    public string FileStem => string.IsNullOrWhiteSpace(FileName) ? "App" : FileName.Trim();

    /// <summary>获取用于显示的文本。</summary>
    public string DisplayText => Message?.ToString() ?? string.Empty;
}
