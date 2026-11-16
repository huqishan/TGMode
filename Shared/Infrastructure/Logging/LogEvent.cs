using Shared.Infrastructure.Events;

namespace Shared.Infrastructure.Logging;

/// <summary>日志消息事件：界面或其他订阅者通过事件聚合器订阅，实时接收日志。</summary>
public sealed class LogEvent : PubSubEvent<LogMessage>
{
}
