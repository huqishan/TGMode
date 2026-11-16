namespace Shared.Infrastructure.Logging;

/// <summary>日志级别，表示消息的严重程度；未指定分类时也作为落盘文件夹名。</summary>
public enum LogLevel
{
    /// <summary>调试信息。</summary>
    Debug,

    /// <summary>普通运行信息。</summary>
    Info,

    /// <summary>需要关注的异常情况。</summary>
    Warning,

    /// <summary>错误。</summary>
    Error
}
