using ControlLibrary.Controls.FlowchartEditor.Models;
using Module.Business.Features.LuaScriptConfiguration.Models;
using Module.Business.Features.SchemeConfiguration.Models;
using Module.Business.Features.StationConfiguration.Models;
using Module.Business.Features.StationConfiguration;
using Module.Business.Features.StationConfiguration.Services;
using Module.Business.Features.SchemeConfiguration.ViewModels.PresentationModels;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

/// <summary>流程图执行控制服务，负责按工位启动、暂停、继续和停止流程图。</summary>
public class FlowchartExecutionService
{
    /// <summary>本次流程图执行使用的工位上下文；由静态入口创建并注入。</summary>
    private readonly BusinessExecutionContext _context;

    /// <summary>创建流程图执行服务实例。</summary>
    private FlowchartExecutionService(BusinessExecutionContext context)
    {
        _context = context;
    }

    #region 流程图执行生命周期事件

    /// <summary>流程图执行前事件，可通过 <see cref="FlowchartExecutionEventArgs.Cancel"/> 取消执行。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? BeforeFlowchartExecuting;

    /// <summary>流程图开始执行事件，在进入节点执行循环前触发。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? FlowchartExecuting;

    /// <summary>流程图执行后事件，包含执行结果、开始时间、结束时间和耗时。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? AfterFlowchartExecuted;

    /// <summary>节点执行前事件，可通过 <see cref="FlowchartExecutionEventArgs.Cancel"/> 取消执行。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? BeforeNodeExecuting;

    /// <summary>节点执行中事件，在节点操作正式执行前触发。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? NodeExecuting;

    /// <summary>节点执行后事件，包含单个节点操作结果。</summary>
    public static event EventHandler<FlowchartExecutionEventArgs>? AfterNodeExecuted;

    #endregion

    #region 对外执行与控制入口

    /// <summary>
    /// 根据工位名称或工位编码读取配置并执行流程图；同一工位同时只允许一个任务运行。
    /// </summary>
    /// <param name="stationName">工位名称或工位编码。</param>
    /// <param name="nodeExecutionIntervalMilliseconds">节点完成后的可控等待时间；默认不等待。</param>
    /// <param name="maxExecutionSteps">允许执行的最大节点数；为空时不限制循环次数。</param>
    /// <returns>包含执行状态、消息、日志和耗时的流程图执行结果。</returns>
    public static async Task<ExecutionResult> ExecuteAsync(
        string stationName,
        int nodeExecutionIntervalMilliseconds = 0,
        int? maxExecutionSteps = null)
    {
        string stationNameOrCode = StationExecutionHost.NormalizeRequiredText(stationName);
        if (string.IsNullOrWhiteSpace(stationNameOrCode))
        {
            return ExecutionResult.Failure("工位名称不能为空。");
        }

        StationProfile? station;
        try
        {
            // 配置读取涉及磁盘 IO，放到后台线程，避免从界面启动流程时阻塞 UI。
            StationConfigurationCatalog catalog = await Task.Run(StationConfigurationStore.LoadCatalog).ConfigureAwait(false);
            station = catalog.Stations.FirstOrDefault(item =>
                string.Equals(item.StationName?.Trim(), stationNameOrCode, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.StationCode?.Trim(), stationNameOrCode, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            return ExecutionResult.Failure(
                $"加载工位配置失败：{ex.Message}");
        }

        if (station is null)
        {
            return ExecutionResult.Failure(
                $"未找到工位：{stationNameOrCode}。");
        }

        string registeredStationName = StationExecutionHost.NormalizeRequiredText(station.StationName);
        if (string.IsNullOrWhiteSpace(registeredStationName))
        {
            return ExecutionResult.Failure(
                $"工位 {stationNameOrCode} 没有有效名称。");
        }

        if (!station.IsEnabled)
        {
            return ExecutionResult.Failure(
                $"工位 {registeredStationName} 已停用。");
        }

        if (!StationExecutionHost.TryStart(
                registeredStationName,
                registeredStationName,
                ExecutionKind.Flowchart,
                out BusinessExecutionContext context,
                out string reason))
        {
            return ExecutionResult.Failure(reason);
        }

        try
        {
            FlowchartDocument flowchartDocument = StationProfile.CloneFlowchartDocument(station.FlowchartDocument);
            FlowchartExecutionService execution = new(context);
            ExecutionResult result = await StationExecutionHost
                .GuardAsync(context, () => execution.ExecuteFlowchartAsync(
                    registeredStationName,
                    flowchartDocument,
                    Math.Max(0, nodeExecutionIntervalMilliseconds),
                    maxExecutionSteps.HasValue ? Math.Max(1, maxExecutionSteps.Value) : null))
                .ConfigureAwait(false);

            // 流程图级结束事件统一在此触发，正常完成、失败与停止都会发布一次。
            Raise(AfterFlowchartExecuted, FlowchartExecutionEventArgs.CreateFlowchart(
                registeredStationName,
                registeredStationName,
                result.IsSuccess,
                result.Message,
                null));
            return result;
        }
        finally
        {
            StationExecutionHost.Finish(registeredStationName, context);
        }
    }

    /// <summary>暂停指定工位当前正在运行的流程图。</summary>
    public static ExecutionControlActionResult Pause(string stationName)
    {
        return StationExecutionHost.Pause(StationExecutionHost.NormalizeRequiredText(stationName));
    }

    /// <summary>继续指定工位已暂停的流程图。</summary>
    public static ExecutionControlActionResult Continue(string stationName)
    {
        return StationExecutionHost.Continue(StationExecutionHost.NormalizeRequiredText(stationName));
    }

    /// <summary>请求停止指定工位当前正在运行的流程图。</summary>
    public static ExecutionControlActionResult Stop(string stationName)
    {
        return StationExecutionHost.Stop(StationExecutionHost.NormalizeRequiredText(stationName));
    }

    /// <summary>获取当前所有正在运行的流程图快照。</summary>
    public static IReadOnlyList<FlowchartExecutionSnapshot> GetActiveExecutions()
    {
        return StationExecutionHost.GetActiveContexts()
            .Where(context => context.Kind == ExecutionKind.Flowchart)
            .Select(context => new FlowchartExecutionSnapshot(
                context.StationName,
                context.OwnerName,
                context.IsPaused,
                context.StartTime,
                null,
                DateTime.Now - context.StartTime,
                Array.Empty<string>()))
            .OrderBy(item => item.StationName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.FlowchartName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    #endregion

    #region 流程图与节点执行编排

    /// <summary>编排单个流程图的完整执行过程。</summary>
    private async Task<ExecutionResult> ExecuteFlowchartAsync(
        string flowchartName,
        FlowchartDocument flowchartDocument,
        int nodeExecutionIntervalMilliseconds,
        int? maxExecutionSteps)
    {
        DateTime startTime = DateTime.Now;
        FlowchartExecutionEventArgs beforeArgs = FlowchartExecutionEventArgs.CreateFlowchart(
            _context.StationName,
            flowchartName,
            startTime: startTime);
        Raise(BeforeFlowchartExecuting, beforeArgs);
        if (beforeArgs.Cancel)
        {
            return ExecutionResult.Canceled("Flowchart execution was canceled before start.");
        }

        _context.AddLog($"Start flowchart '{flowchartName}' on station '{_context.StationName}'.");
        Raise(FlowchartExecuting, FlowchartExecutionEventArgs.CreateFlowchart(
            _context.StationName,
            flowchartName,
            message: "Flowchart is executing.",
            startTime: startTime));

        FlowchartDocument document = StationProfile.CloneFlowchartDocument(flowchartDocument);
        Dictionary<Guid, FlowchartNodeDocument> nodesById = document.Nodes
            .Where(node => node is not null)
            .GroupBy(node => node.Id)
            .ToDictionary(group => group.Key, group => group.First());
        FlowchartNodeDocument? currentNode = GetExecutionStartNode(document);
        if (currentNode is null)
        {
            return FinishFlowchart(flowchartName, false, "Flowchart is empty.");
        }

        FlowchartNodeDocument startNode = currentNode;
        // 判断与处理节点共用上下文的返回值字典，跨节点共享前序结果。
        int stepIndex = 1;
        while (!maxExecutionSteps.HasValue || stepIndex <= maxExecutionSteps.Value)
        {
            await _context.WaitIfPausedAsync().ConfigureAwait(false);
            _context.ThrowIfCancellationRequested();

            ExecutionResult nodeResult = await ExecuteNodeAsync(
                    flowchartName,
                    currentNode,
                    stepIndex)
                .ConfigureAwait(false);
            if (currentNode.Kind != FlowchartNodeKind.Decision && !nodeResult.IsSuccess)
            {
                return FinishFlowchart(flowchartName, false, nodeResult.Message);
            }

            // 节点间隔由调用场景决定；默认正式调用不等待，工位配置页面可传入动画展示时间。
            // 延时走上下文的分段可控实现：间隔期间同样响应暂停与取消请求。
            if (nodeExecutionIntervalMilliseconds > 0)
            {
                await _context.DelayWithControlAsync(nodeExecutionIntervalMilliseconds).ConfigureAwait(false);
            }

            if (currentNode.Kind == FlowchartNodeKind.End)
            {
                return FinishFlowchart(flowchartName, true, $"Flowchart '{flowchartName}' finished in {stepIndex} node(s).");
            }

            FlowchartConnectionDocument? nextConnection = GetNextExecutionConnection(
                currentNode,
                document.Connections,
                nodeResult.IsSuccess);
            if (nextConnection is null)
            {
                return FinishFlowchart(flowchartName, true, $"Flowchart stopped at node '{ResolveNodeName(currentNode)}' because no outgoing connection was found.");
            }

            if (!nodesById.TryGetValue(nextConnection.TargetNodeId, out FlowchartNodeDocument? nextNode))
            {
                return FinishFlowchart(flowchartName, false, $"Next node of '{ResolveNodeName(currentNode)}' was not found.");
            }

            // 循环连线绕回起点：清空上一轮数据，实现每轮循环的数据隔离。
            if (nextNode.Id == startNode.Id)
            {
                _context.ResetDatas(Enumerable.Empty<KeyValuePair<string, string>>());
            }

            currentNode = nextNode;
            stepIndex++;
        }

        return FinishFlowchart(
            flowchartName,
            false,
            $"Flowchart stopped after reaching max step count {maxExecutionSteps!.Value}.");
    }

    /// <summary>执行单个流程图节点并生成执行结果；判断块的求值结果编码进 IsSuccess，供连线选择使用。</summary>
    private async Task<ExecutionResult> ExecuteNodeAsync(
        string flowchartName,
        FlowchartNodeDocument node,
        int stepIndex)
    {
        DateTime startTime = DateTime.Now;
        string nodeName = ResolveNodeName(node);
        FlowchartExecutionEventArgs beforeArgs = FlowchartExecutionEventArgs.CreateNode(
            _context.StationName,
            flowchartName,
            node,
            stepIndex,
            startTime: startTime);
        Raise(BeforeNodeExecuting, beforeArgs);
        if (beforeArgs.Cancel)
        {
            return ExecutionResult.Canceled($"Node '{nodeName}' execution was canceled before start.");
        }

        _context.AddLog($"Start node {stepIndex}: {nodeName}.");
        Raise(NodeExecuting, FlowchartExecutionEventArgs.CreateNode(
            _context.StationName,
            flowchartName,
            node,
            stepIndex,
            message: "Node is executing.",
            startTime: startTime));

        object? result = null;
        string message = $"Node {stepIndex} finished: {nodeName}.";
        bool isSuccess = true;

        //if (node.Kind == FlowchartNodeKind.Decision)
        //{
        //    // 判断块必须包含可用的步骤实体并执行其中的条件配置，禁止在载荷缺失时按普通节点静默通过。
        //    if (!TryReadNodeOperation(node, out WorkStepOperation? decisionOperation))
        //    {
        //        isSuccess = false;
        //        message = $"Node {stepIndex} failed: decision configuration is missing or invalid.";
        //    }
        //    else
        //    {
        //        isSuccess = TryEvaluateDecisionOperation(decisionOperation, out bool decisionResult, out message);
        //        decisionState = decisionResult ? FlowchartNodeDecisionState.Success : FlowchartNodeDecisionState.Failure;
        //        result = decisionResult;
        //        if (isSuccess)
        //        {
        //            message = $"Node {stepIndex} decision result: {(decisionResult ? "True" : "False")}.";
        //        }
        //    }
        //}
        if ((node.Kind == FlowchartNodeKind.Process || node.Kind == FlowchartNodeKind.Decision) &&
                 TryReadNodeOperation(node, out WorkStepOperation? operation))
        {
            // 执行器会重置数据字典：步骤输入参数与条件左右值必须在此处（外层作用域）预解析后传入。
            Dictionary<string, string> parameterValues = BusinessExecutionService
                .ResolveNodeParameterValues(_context, operation);
            // 跨节点共享前序结果：把上下文已积累的数据整体带入节点作用域作为取值基线；
            // 节点执行以开始时的数据快照做 diff，前序数据不会被误计为本节点的返回值。
            foreach (KeyValuePair<string, string> item in _context.Datas)
            {
                parameterValues.TryAdd(item.Key, item.Value);
            }
            WorkStepOperation executionOperation = operation;
            if (node.Kind == FlowchartNodeKind.Decision)
            {
                // 判断块的条件配置是求值本体而非步骤执行前提：
                // 关闭副本上的条件执行开关，避免编排把条件不满足当作“跳过步骤”，确保走到“判断”求值分支。
                executionOperation = operation.Clone();
                executionOperation.ConditionExecution.IsEnabled = false;
            }

            ExecutionResult output = await new BusinessExecutionService(_context)
                .ExecuteAsync(nodeName, parameterValues, new[] { executionOperation })
                .ConfigureAwait(false);

            isSuccess = (output.IsSuccess);
            message = (output.IsSuccess)
                ? $"Node {stepIndex} finished: {operation.Summary}."
                : $"Node {stepIndex} failed: {output.Message}";
            if (node.Kind == FlowchartNodeKind.Decision)
            {
                // “判断”操作把求值结果编码进 IsSuccess：True 走右侧连线，False 与求值错误走左侧连线。
                result = output.IsSuccess;
                message = output.IsSuccess
                    ? $"Node {stepIndex} decision result: True."
                    : $"Node {stepIndex} decision failed: {output.Message}";
            }
        }

        DateTime endTime = DateTime.Now;
        _context.AddLog(message);
        Raise(AfterNodeExecuted, FlowchartExecutionEventArgs.CreateNode(
            _context.StationName,
            flowchartName,
            node,
            stepIndex,
            isSuccess,
            message,
            result,
            startTime,
            endTime));

        return isSuccess
            ? ExecutionResult.Success(message)
            : ExecutionResult.Failure(message);
    }

    #endregion

    #region 节点连线与判断规则

    /// <summary>获取流程图执行入口节点。</summary>
    private static FlowchartNodeDocument? GetExecutionStartNode(FlowchartDocument document)
    {
        return document.Nodes
            .OrderByDescending(node => node.Kind == FlowchartNodeKind.Start)
            .ThenBy(node => node.Y)
            .ThenBy(node => node.X)
            .FirstOrDefault();
    }

    /// <summary>根据节点类型和执行结果选择下一条连线；判断块按 IsSuccess 走右侧（成功）或左侧（失败）。</summary>
    private static FlowchartConnectionDocument? GetNextExecutionConnection(
        FlowchartNodeDocument node,
        IReadOnlyList<FlowchartConnectionDocument> connections,
        bool isSuccess)
    {
        List<FlowchartConnectionDocument> outgoingConnections = connections
            .Where(connection => connection.SourceNodeId == node.Id)
            .ToList();

        if (outgoingConnections.Count == 0)
        {
            return null;
        }

        if (node.Kind == FlowchartNodeKind.Decision)
        {
            FlowchartAnchor decisionAnchor = isSuccess ? FlowchartAnchor.Right : FlowchartAnchor.Left;
            return outgoingConnections.FirstOrDefault(connection => connection.SourceAnchor == decisionAnchor);
        }

        FlowchartAnchor[] priorityOrder =
        {
            FlowchartAnchor.Bottom,
            FlowchartAnchor.Right,
            FlowchartAnchor.Left,
            FlowchartAnchor.Top
        };

        return outgoingConnections
            .OrderBy(connection => Array.IndexOf(priorityOrder, connection.SourceAnchor))
            .FirstOrDefault();
    }
    #endregion

    #region 操作解析与通用工具

    /// <summary>结束流程图执行并生成统一结果。</summary>
    private ExecutionResult FinishFlowchart(
        string flowchartName,
        bool isSuccess,
        string message)
    {
        _context.AddLog(message);
        return isSuccess
            ? ExecutionResult.Success(message)
            : ExecutionResult.Failure(message);
    }
    /// <summary>尝试从节点元数据解析步骤操作。</summary>
    private static bool TryReadNodeOperation(FlowchartNodeDocument node, out WorkStepOperation operation)
    {
        operation = new WorkStepOperation();
        if (string.IsNullOrWhiteSpace(node.MetadataJson))
        {
            return false;
        }

        try
        {
            WorkStepOperation? parsed = JsonSerializer.Deserialize<WorkStepOperation>(node.MetadataJson);
            if (parsed is null)
            {
                return false;
            }

            operation = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>解析节点的首行文本作为名称，无文本时按节点类型给出默认名称。</summary>
    private static string ResolveNodeName(FlowchartNodeDocument node)
    {
        string[] lines = (node.Text ?? string.Empty)
            .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

        return lines
            .Select(line => line?.Trim() ?? string.Empty)
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))
            ?? GetDefaultNodeName(node.Kind);
    }

    /// <summary>获取指定节点类型的默认显示名称。</summary>
    private static string GetDefaultNodeName(FlowchartNodeKind nodeKind)
    {
        return nodeKind switch
        {
            FlowchartNodeKind.Start => "开始",
            FlowchartNodeKind.Decision => "判断",
            FlowchartNodeKind.End => "结束",
            _ => "处理"
        };
    }

    /// <summary>触发流程图执行事件。</summary>
    private static void Raise(EventHandler<FlowchartExecutionEventArgs>? handler, FlowchartExecutionEventArgs args)
    {
        handler?.Invoke(null, args);
    }

    #endregion
}

#region 流程图执行事件与快照模型

/// <summary>流程图与节点生命周期事件参数。</summary>
public sealed class FlowchartExecutionEventArgs : EventArgs
{
    /// <summary>创建流程图执行事件参数。</summary>
    private FlowchartExecutionEventArgs(
        string stationName,
        string flowchartName,
        Guid? nodeId,
        string nodeName,
        FlowchartNodeKind? nodeKind,
        int nodeIndex,
        bool? isSuccess,
        string message,
        object? result,
        DateTime? startTime,
        DateTime? endTime)
    {
        StationName = stationName;
        FlowchartName = flowchartName;
        NodeId = nodeId;
        NodeName = nodeName;
        NodeKind = nodeKind;
        NodeIndex = nodeIndex;
        IsSuccess = isSuccess;
        Message = message;
        Result = result;
        StartTime = startTime;
        EndTime = endTime;
        ExecutionTime = startTime.HasValue && endTime.HasValue
            ? endTime.Value - startTime.Value
            : null;
    }

    /// <summary>获取工位名称。</summary>
    public string StationName { get; }

    /// <summary>获取流程图名称。</summary>
    public string FlowchartName { get; }

    /// <summary>获取节点标识；流程图级事件为空。</summary>
    public Guid? NodeId { get; }

    /// <summary>获取节点名称。</summary>
    public string NodeName { get; }

    /// <summary>获取节点类型。</summary>
    public FlowchartNodeKind? NodeKind { get; }

    /// <summary>获取节点序号。</summary>
    public int NodeIndex { get; }

    /// <summary>获取执行是否成功；执行前事件可能为空。</summary>
    public bool? IsSuccess { get; }

    /// <summary>获取执行状态消息。</summary>
    public string Message { get; }

    /// <summary>获取节点返回值。</summary>
    public object? Result { get; }

    /// <summary>获取开始时间。</summary>
    public DateTime? StartTime { get; }

    /// <summary>获取结束时间。</summary>
    public DateTime? EndTime { get; }

    /// <summary>获取本次执行耗时。</summary>
    public TimeSpan? ExecutionTime { get; }

    /// <summary>获取或设置订阅方是否取消后续执行。</summary>
    public bool Cancel { get; set; }

    /// <summary>创建流程图级执行事件参数。</summary>
    internal static FlowchartExecutionEventArgs CreateFlowchart(
        string stationName,
        string flowchartName,
        bool? isSuccess = null,
        string message = "",
        DateTime? startTime = null,
        DateTime? endTime = null)
    {
        return new FlowchartExecutionEventArgs(
            stationName,
            flowchartName,
            null,
            string.Empty,
            null,
            0,
            isSuccess,
            message,
            null,
            startTime,
            endTime);
    }

    /// <summary>创建节点级执行事件参数。</summary>
    internal static FlowchartExecutionEventArgs CreateNode(
        string stationName,
        string flowchartName,
        FlowchartNodeDocument node,
        int nodeIndex,
        bool? isSuccess = null,
        string message = "",
        object? result = null,
        DateTime? startTime = null,
        DateTime? endTime = null)
    {
        return new FlowchartExecutionEventArgs(
            stationName,
            flowchartName,
            node.Id,
            node.Text ?? string.Empty,
            node.Kind,
            nodeIndex,
            isSuccess,
            message,
            result,
            startTime,
            endTime);
    }
}

/// <summary>描述当前工位流程图运行状态的只读快照。</summary>
public sealed record FlowchartExecutionSnapshot(
    string StationName,
    string FlowchartName,
    bool IsPaused,
    DateTime StartTime,
    DateTime? EndTime,
    TimeSpan ExecutionTime,
    IReadOnlyList<string> Steps);

#endregion
