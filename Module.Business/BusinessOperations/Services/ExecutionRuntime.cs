using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

#region 执行闸门

/// <summary>执行闸门的归属类型，用于区分同一工位上的方案与流程图会话。</summary>
internal enum ExecutionKind
{
    /// <summary>方案执行。</summary>
    Scheme,

    /// <summary>流程图执行。</summary>
    Flowchart,

    /// <summary>独立业务执行。</summary>
    Business
}

/// <summary>
/// 执行闸门：方案、流程图与独立业务执行共用的暂停、继续、停止、取消令牌与日志容器。
/// 编排方持有一个闸门，业务执行器只调用其中的暂停等待与取消检查成员。
/// </summary>
internal sealed class ExecutionGate : IDisposable
{
    /// <summary>保护暂停状态、恢复信号与日志集合的同步锁。</summary>
    private readonly object _sync = new();

    /// <summary>本次执行的日志集合。</summary>
    private readonly List<string> _logs = new();

    /// <summary>内部取消令牌源；独立业务执行时为空。</summary>
    private readonly CancellationTokenSource? _cancellationTokenSource;

    /// <summary>本次执行实际使用的取消令牌。</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>暂停期间用于等待继续命令的异步信号。</summary>
    private TaskCompletionSource<bool>? _resumeSignal;

    /// <summary>指示当前执行是否处于暂停状态。</summary>
    private bool _isPaused;

    /// <summary>创建可被暂停与停止的执行闸门。</summary>
    /// <param name="stationName">执行所属工位。</param>
    /// <param name="ownerName">执行主体名称（方案名、流程图名或业务名）。</param>
    /// <param name="startTime">执行开始时间。</param>
    /// <param name="kind">执行归属类型。</param>
    public ExecutionGate(string stationName, string ownerName, DateTime startTime, ExecutionKind kind)
    {
        StationName = stationName ?? string.Empty;
        OwnerName = ownerName ?? string.Empty;
        StartTime = startTime;
        Kind = kind;
        _cancellationTokenSource = new CancellationTokenSource();
        _cancellationToken = _cancellationTokenSource.Token;
    }

    /// <summary>创建仅透传外部取消令牌的独立执行闸门（不支持停止）。</summary>
    /// <param name="cancellationToken">外部传入的取消令牌。</param>
    public ExecutionGate(CancellationToken cancellationToken)
    {
        StationName = string.Empty;
        OwnerName = string.Empty;
        StartTime = DateTime.Now;
        Kind = ExecutionKind.Business;
        _cancellationToken = cancellationToken;
    }

    /// <summary>获取执行归属类型。</summary>
    public ExecutionKind Kind { get; }

    /// <summary>获取执行所属工位。</summary>
    public string StationName { get; }

    /// <summary>获取执行主体名称。</summary>
    public string OwnerName { get; }

    /// <summary>获取执行开始时间。</summary>
    public DateTime StartTime { get; }

    /// <summary>获取当前执行的取消令牌。</summary>
    public CancellationToken CancellationToken => _cancellationToken;

    /// <summary>获取当前是否处于暂停状态。</summary>
    public bool IsPaused
    {
        get
        {
            lock (_sync)
            {
                return _isPaused;
            }
        }
    }

    /// <summary>获取执行日志的只读快照。</summary>
    public IReadOnlyList<string> Logs
    {
        get
        {
            lock (_sync)
            {
                return _logs.ToList();
            }
        }
    }

    /// <summary>将当前执行切换为暂停状态。</summary>
    public bool Pause()
    {
        lock (_sync)
        {
            if (_isPaused)
            {
                return false;
            }

            _isPaused = true;
            _resumeSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return true;
        }
    }

    /// <summary>恢复已经暂停的执行。</summary>
    public bool Resume()
    {
        TaskCompletionSource<bool>? resumeSignal;
        lock (_sync)
        {
            if (!_isPaused)
            {
                return false;
            }

            _isPaused = false;
            resumeSignal = _resumeSignal;
            _resumeSignal = null;
        }

        resumeSignal?.TrySetResult(true);
        return true;
    }

    /// <summary>请求停止当前执行：取消令牌并解除暂停等待。</summary>
    public void Stop()
    {
        _cancellationTokenSource?.Cancel();
        Resume();
    }

    /// <summary>暂停时异步等待继续信号，同时响应取消请求。</summary>
    public async Task WaitIfPausedAsync()
    {
        while (true)
        {
            TaskCompletionSource<bool>? resumeSignal;
            lock (_sync)
            {
                if (!_isPaused)
                {
                    return;
                }

                resumeSignal = _resumeSignal;
            }

            if (resumeSignal is null)
            {
                return;
            }

            await resumeSignal.Task.WaitAsync(CancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>检查当前执行是否已收到取消请求。</summary>
    public void ThrowIfCancellationRequested()
    {
        CancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>追加一条执行日志。</summary>
    public void AddLog(string message)
    {
        lock (_sync)
        {
            _logs.Add(message);
        }
    }

    /// <summary>释放执行闸门占用的取消令牌资源。</summary>
    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
    }
}

#endregion

#region 执行结果模型

/// <summary>方案、流程图与业务执行共用的结果模型。</summary>
public sealed class ExecutionResult
{
    /// <summary>创建执行结果。</summary>
    private ExecutionResult(
        bool isSuccess,
        bool isCanceled,
        string message,
        string name,
        object? result,
        IReadOnlyList<string>? logs,
        DateTime? startTime,
        DateTime? endTime)
    {
        IsSuccess = isSuccess;
        IsCanceled = isCanceled;
        Message = message ?? string.Empty;
        Name = name ?? string.Empty;
        Result = result;
        Logs = logs ?? Array.Empty<string>();
        StartTime = startTime;
        EndTime = endTime;
        ExecutionTime = startTime.HasValue && endTime.HasValue
            ? endTime.Value - startTime.Value
            : null;
    }

    /// <summary>获取执行是否成功。</summary>
    public bool IsSuccess { get; }

    /// <summary>获取执行是否被取消。</summary>
    public bool IsCanceled { get; }

    /// <summary>获取结果说明。</summary>
    public string Message { get; }

    /// <summary>获取执行主体名称（方案名、流程图名或业务名）。</summary>
    public string Name { get; }

    /// <summary>获取最后一个步骤的返回值。</summary>
    public object? Result { get; }

    /// <summary>获取执行日志。</summary>
    public IReadOnlyList<string> Logs { get; }

    /// <summary>获取开始时间。</summary>
    public DateTime? StartTime { get; }

    /// <summary>获取结束时间。</summary>
    public DateTime? EndTime { get; }

    /// <summary>获取执行耗时。</summary>
    public TimeSpan? ExecutionTime { get; }

    /// <summary>创建成功的执行结果。</summary>
    public static ExecutionResult CreateSuccess(
        string message,
        string name = "",
        object? result = null,
        IReadOnlyList<string>? logs = null,
        DateTime? startTime = null,
        DateTime? endTime = null)
    {
        return new ExecutionResult(true, false, message, name, result, logs, startTime, endTime);
    }

    /// <summary>创建失败的执行结果。</summary>
    public static ExecutionResult CreateFailure(
        string message,
        string name = "",
        object? result = null,
        IReadOnlyList<string>? logs = null,
        DateTime? startTime = null,
        DateTime? endTime = null)
    {
        return new ExecutionResult(false, false, message, name, result, logs, startTime, endTime);
    }

    /// <summary>创建已取消的执行结果。</summary>
    public static ExecutionResult CreateCanceled(
        string message,
        string name = "",
        IReadOnlyList<string>? logs = null,
        DateTime? startTime = null,
        DateTime? endTime = null)
    {
        return new ExecutionResult(false, true, message, name, null, logs, startTime, endTime);
    }
}

/// <summary>暂停、继续和停止等执行控制命令的结果。</summary>
public sealed class ExecutionControlActionResult
{
    /// <summary>创建执行控制结果。</summary>
    public ExecutionControlActionResult(bool isSuccess, string message)
    {
        IsSuccess = isSuccess;
        Message = message ?? string.Empty;
    }

    /// <summary>获取控制命令是否执行成功。</summary>
    public bool IsSuccess { get; }

    /// <summary>获取控制结果说明。</summary>
    public string Message { get; }

    /// <summary>创建成功的执行控制结果。</summary>
    public static ExecutionControlActionResult CreateSuccess(string message)
    {
        return new ExecutionControlActionResult(true, message);
    }

    /// <summary>创建失败的执行控制结果。</summary>
    public static ExecutionControlActionResult CreateFailure(string message)
    {
        return new ExecutionControlActionResult(false, message);
    }
}

#endregion

#region 工位执行宿主

/// <summary>
/// 按工位占用执行会话的宿主：统一两条编排链路的互斥注册、暂停、继续、停止与异常收尾。
/// </summary>
internal static class StationExecutionHost
{
    /// <summary>当前正在执行的会话，以工位作为唯一占用键。</summary>
    private static readonly ConcurrentDictionary<string, ExecutionGate> ActiveGates =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>尝试占用工位，成功时返回本次执行的闸门。</summary>
    /// <param name="stationNo">工位编号或名称。</param>
    /// <param name="ownerName">执行主体名称（方案名或流程图名）。</param>
    /// <param name="kind">执行归属类型。</param>
    /// <param name="gate">占用成功后的执行闸门。</param>
    /// <param name="message">占用失败的原因。</param>
    public static bool TryStart(
        string stationNo,
        string ownerName,
        ExecutionKind kind,
        out ExecutionGate gate,
        out string message)
    {
        ExecutionGate candidate = new(stationNo, ownerName, DateTime.Now, kind);
        if (ActiveGates.TryAdd(stationNo, candidate))
        {
            gate = candidate;
            message = string.Empty;
            return true;
        }

        string runningOwner = ActiveGates.TryGetValue(stationNo, out ExecutionGate? running) ? running.OwnerName : string.Empty;
        candidate.Dispose();
        gate = null!;
        message = string.IsNullOrWhiteSpace(runningOwner)
            ? $"工位 {stationNo} 已有正在执行的任务。"
            : $"工位 {stationNo} 正在执行 {runningOwner}，无法重复启动。";
        return false;
    }

    /// <summary>释放工位占用并释放闸门资源。</summary>
    public static void Finish(string stationNo, ExecutionGate gate)
    {
        ActiveGates.TryRemove(new KeyValuePair<string, ExecutionGate>(stationNo, gate));
        gate.Dispose();
    }

    /// <summary>统一把执行体异常转换为取消或失败结果，避免两条编排链路各写一份收尾。</summary>
    public static async Task<ExecutionResult> GuardAsync(ExecutionGate gate, Func<Task<ExecutionResult>> body)
    {
        try
        {
            return await body().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ExecutionResult.CreateCanceled(
                $"{gate.OwnerName} 执行已停止。",
                gate.OwnerName,
                gate.Logs,
                gate.StartTime,
                DateTime.Now);
        }
        catch (Exception ex)
        {
            return ExecutionResult.CreateFailure(
                $"{gate.OwnerName} 执行失败：{ex.Message}",
                gate.OwnerName,
                logs: gate.Logs,
                startTime: gate.StartTime,
                endTime: DateTime.Now);
        }
    }

    /// <summary>获取指定工位当前运行的闸门。</summary>
    public static bool TryGet(string stationNo, out ExecutionGate gate, out string message)
    {
        if (ActiveGates.TryGetValue(stationNo, out ExecutionGate? running))
        {
            gate = running;
            message = string.Empty;
            return true;
        }

        gate = null!;
        message = $"工位 {stationNo} 没有正在执行的任务。";
        return false;
    }

    /// <summary>暂停指定工位正在运行的任务。</summary>
    public static ExecutionControlActionResult Pause(string stationNo)
    {
        if (!TryGet(stationNo, out ExecutionGate gate, out string message))
        {
            return ExecutionControlActionResult.CreateFailure(message);
        }

        return gate.Pause()
            ? ExecutionControlActionResult.CreateSuccess($"工位 {stationNo} 的执行已暂停。")
            : ExecutionControlActionResult.CreateSuccess($"工位 {stationNo} 的执行已处于暂停状态。");
    }

    /// <summary>继续指定工位已暂停的任务。</summary>
    public static ExecutionControlActionResult Continue(string stationNo)
    {
        if (!TryGet(stationNo, out ExecutionGate gate, out string message))
        {
            return ExecutionControlActionResult.CreateFailure(message);
        }

        return gate.Resume()
            ? ExecutionControlActionResult.CreateSuccess($"工位 {stationNo} 的执行已继续。")
            : ExecutionControlActionResult.CreateSuccess($"工位 {stationNo} 的执行未处于暂停状态。");
    }

    /// <summary>请求停止指定工位正在运行的任务。</summary>
    public static ExecutionControlActionResult Stop(string stationNo)
    {
        if (!TryGet(stationNo, out ExecutionGate gate, out string message))
        {
            return ExecutionControlActionResult.CreateFailure(message);
        }

        gate.Stop();
        return ExecutionControlActionResult.CreateSuccess($"已向工位 {stationNo} 的执行发送停止请求。");
    }

    /// <summary>获取当前所有正在执行的闸门快照。</summary>
    public static IReadOnlyList<ExecutionGate> GetActiveGates()
    {
        return ActiveGates.Values.ToList();
    }

    /// <summary>规范化必填文本，空值统一返回空字符串。</summary>
    public static string NormalizeRequiredText(string? value)
    {
        return value?.Trim() ?? string.Empty;
    }
}

#endregion
