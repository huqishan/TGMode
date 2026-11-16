using ControlLibrary.Models.EventsModels.Test;
using Module.Business.Features.LuaScriptConfiguration.Models;
using Module.Business.Features.SchemeConfiguration.Models;
using Module.Business.Features.StationConfiguration.Models;
using Module.Business.Features.BusinessConfiguration.Services;
using Module.Business.Features.SchemeConfiguration.Services;
using Module.Business.Features.BusinessConfiguration.ViewModels.PresentationModels;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Module.Business.Features.SchemeConfiguration.ViewModels.PresentationModels;
using Shared.Infrastructure.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

/// <summary>
/// 方案执行实例：每次方案执行创建独立实体，持有本次运行的上下文与状态发布能力。
/// 编排职责保留在本类，步骤执行统一委托业务执行器完成。
/// </summary>
public sealed class SchemeExecutionService
{
    #region 静态配置

    /// <summary>用于发布测试状态事件的事件聚合器。</summary>
    private static IEventAggregator? _eventAggregator;

    /// <summary>配置方案执行状态发布所使用的事件聚合器。</summary>
    public static void ConfigureEventAggregator(IEventAggregator eventAggregator)
    {
        _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));
    }

    #endregion

    #region 实例状态

    /// <summary>本次方案运行的上下文（含工位、方案名、取消令牌与日志）。</summary>
    private readonly BusinessExecutionContext _context;

    /// <summary>创建方案执行实例。</summary>
    /// <param name="context">本次执行的上下文。</param>
    private SchemeExecutionService(BusinessExecutionContext context)
    {
        _context = context;
    }

    #endregion

    #region 方案执行与控制入口

    /// <summary>按工位与方案名称执行整个方案；同一工位同时只允许一个任务运行。</summary>
    public static async Task<ExecutionResult> ExecuteAsync(string stationNo, string schemeName)
    {
        string station = StationExecutionHost.NormalizeRequiredText(stationNo);
        string name = StationExecutionHost.NormalizeRequiredText(schemeName);
        if (string.IsNullOrWhiteSpace(station))
        {
            return ExecutionResult.Failure("工位编号不能为空。");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return ExecutionResult.Failure("方案名称不能为空。");
        }

        PublishTestStatus(station, "准备测试", name, $"准备执行测试方案：{name}");

        (SchemeProfile? scheme, string loadMessage) = await TryLoadSchemeAsync(name, byId: false).ConfigureAwait(false);
        if (scheme is null)
        {
            PublishTestStatus(station, "加载失败", name, loadMessage, false);
            return ExecutionResult.Failure(loadMessage);
        }

        if (!StationExecutionHost.TryStart(station, scheme.SchemeName, ExecutionKind.Scheme, out BusinessExecutionContext context, out string reason))
        {
            PublishTestStatus(station, "启动失败", name, reason, false);
            return ExecutionResult.Failure(reason);
        }

        try
        {
            SchemeExecutionService execution = new(context);
            ExecutionResult result = await StationExecutionHost
                .GuardAsync(context, () => execution.RunSchemeAsync(scheme.Clone()))
                .ConfigureAwait(false);
            PublishTestStatus(station, ResolveStatusText(result, isSingleStep: false), name, result.Message, result.IsSuccess);
            return result;
        }
        finally
        {
            StationExecutionHost.Finish(station, context);
        }
    }

    /// <summary>按方案与业务标识执行选中的单个业务。</summary>
    public static async Task<ExecutionResult> ExecuteBusinessStepAsync(
        string stationNo,
        string schemeId,
        string businessStepId)
    {
        string station = StationExecutionHost.NormalizeRequiredText(stationNo);
        string normalizedSchemeId = StationExecutionHost.NormalizeRequiredText(schemeId);
        string normalizedBusinessStepId = StationExecutionHost.NormalizeRequiredText(businessStepId);
        if (string.IsNullOrWhiteSpace(station) ||
            string.IsNullOrWhiteSpace(normalizedSchemeId) ||
            string.IsNullOrWhiteSpace(normalizedBusinessStepId))
        {
            return ExecutionResult.Failure("工位、方案和业务标识不能为空。");
        }

        (SchemeProfile? scheme, string loadMessage) = await TryLoadSchemeAsync(normalizedSchemeId, byId: true)
            .ConfigureAwait(false);
        if (scheme is null)
        {
            PublishTestStatus(station, "执行失败", string.Empty, loadMessage, false);
            return ExecutionResult.Failure(loadMessage);
        }

        SchemeBusinessStepItem? schemeStep = scheme.Steps.FirstOrDefault(item =>
            string.Equals(item.Id, normalizedBusinessStepId, StringComparison.OrdinalIgnoreCase));
        if (schemeStep is null)
        {
            string message = $"方案 {scheme.SchemeName} 中未找到选中的业务。";
            PublishTestStatus(station, "执行失败", scheme.SchemeName, message, false);
            return ExecutionResult.Failure(message);
        }

        if (!StationExecutionHost.TryStart(station, scheme.SchemeName, ExecutionKind.Scheme, out BusinessExecutionContext context, out string reason))
        {
            PublishTestStatus(station, "启动失败", scheme.SchemeName, reason, false);
            return ExecutionResult.Failure(reason);
        }

        int businessStepIndex = scheme.Steps.IndexOf(schemeStep) + 1;
        try
        {
            SchemeExecutionService execution = new(context);
            ExecutionResult result = await StationExecutionHost
                .GuardAsync(context, () => execution.RunSingleBusinessStepAsync(scheme, schemeStep, businessStepIndex))
                .ConfigureAwait(false);
            PublishTestStatus(station, ResolveStatusText(result, isSingleStep: true), scheme.SchemeName, result.Message, result.IsSuccess);
            return result;
        }
        finally
        {
            StationExecutionHost.Finish(station, context);
        }
    }

    /// <summary>暂停指定工位当前正在运行的方案。</summary>
    public static ExecutionControlActionResult Pause(string stationNo)
    {
        return StationExecutionHost.Pause(StationExecutionHost.NormalizeRequiredText(stationNo));
    }

    /// <summary>继续指定工位当前已暂停的方案。</summary>
    public static ExecutionControlActionResult Continue(string stationNo)
    {
        return StationExecutionHost.Continue(StationExecutionHost.NormalizeRequiredText(stationNo));
    }

    /// <summary>请求停止指定工位当前正在运行的方案。</summary>
    public static ExecutionControlActionResult Stop(string stationNo)
    {
        return StationExecutionHost.Stop(StationExecutionHost.NormalizeRequiredText(stationNo));
    }

    /// <summary>获取当前所有正在运行的方案快照。</summary>
    public static IReadOnlyList<SchemeExecutionSnapshot> GetActiveExecutions()
    {
        return StationExecutionHost.GetActiveContexts()
            .Where(context => context.Kind == ExecutionKind.Scheme)
            .Select(context => new SchemeExecutionSnapshot(
                context.StationName,
                context.OwnerName,
                context.IsPaused,
                context.StartTime,
                null,
                DateTime.Now - context.StartTime,
                Array.Empty<string>()))
            .OrderBy(item => item.StationNo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.SchemeName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    #endregion

    #region 方案与业务编排

    /// <summary>按顺序执行方案中的全部业务，遇失败或取消立即返回。</summary>
    private async Task<ExecutionResult> RunSchemeAsync(SchemeProfile scheme)
    {
        _context.AddLog($"开始执行方案：{scheme.SchemeName}（工位 {_context.StationName}）。");
        PublishSchemeStatus("测试中", $"测试方案执行中：{scheme.SchemeName}");

        for (int index = 0; index < scheme.Steps.Count; index++)
        {
            SchemeBusinessStepItem schemeStep = scheme.Steps[index];
            if (!schemeStep.IsStartupEnabled)
            {
                _context.AddLog($"跳过业务 {index + 1}：{schemeStep.DisplayName}（未启用）。");
                continue;
            }

            ExecutionResult stepResult = await ExecuteSingleBusinessStepAsync(scheme, schemeStep, index + 1).ConfigureAwait(false);
            if (!stepResult.IsSuccess)
            {
                return stepResult;
            }
        }

        string message = $"方案 {scheme.SchemeName} 执行完成。";
        _context.AddLog(message);
        return ExecutionResult.Success(message);
    }

    /// <summary>执行单个业务（单步测试入口）。</summary>
    private Task<ExecutionResult> RunSingleBusinessStepAsync(
        SchemeProfile scheme,
        SchemeBusinessStepItem schemeStep,
        int businessStepIndex)
    {
        PublishSchemeStatus("单步测试中", $"开始执行业务：{schemeStep.DisplayName}");
        return ExecuteSingleBusinessStepAsync(scheme, schemeStep, businessStepIndex);
    }

    /// <summary>执行单个业务：委托业务执行器按业务名称加载步骤并执行。</summary>
    private async Task<ExecutionResult> ExecuteSingleBusinessStepAsync(
        SchemeProfile scheme,
        SchemeBusinessStepItem schemeStep,
        int businessStepIndex)
    {
        _context.AddLog($"开始执行业务 {businessStepIndex}：{schemeStep.DisplayName}。");
        PublishSchemeStatus("业务执行中", $"正在执行业务 {businessStepIndex}：{schemeStep.DisplayName}");
        // 方案内业务间返回值隔离：每个业务开始前清空上下文的数据字典。
        _context.ResetDatas(Enumerable.Empty<KeyValuePair<string, string>>());

        BusinessExecutionService businessExecution = new(_context);
        businessExecution.StepExecuting += (_, args) => PublishSchemeStatus(
            "步骤执行中",
            $"正在执行步骤 {businessStepIndex}.{args.StepIndex}：{args.Operation.Summary}");
        businessExecution.StepExecuted += (_, args) =>
        {
            if (args.IsSuccess == false)
            {
                PublishSchemeStatus("测试失败", args.Message, false);
            }
        };

        ExecutionResult result = await businessExecution
            .ExecuteAsync(schemeStep.BusinessName, ToParameterDictionary(schemeStep))
            .ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            _context.AddLog(result.Message);
            return ExecutionResult.Failure(result.Message);
        }

        string message = $"业务 {businessStepIndex} 执行完成：{schemeStep.DisplayName}。";
        _context.AddLog(message);
        return ExecutionResult.Success(message);
    }

    #endregion

    #region 配置加载与状态发布

    /// <summary>按名称或标识加载方案配置，失败时返回空配置并给出原因。</summary>
    private static async Task<(SchemeProfile? Scheme, string Message)> TryLoadSchemeAsync(
        string schemeNameOrId,
        bool byId)
    {
        try
        {
            SchemeConfigurationCatalog catalog = await Task.Run(SchemeConfigurationStore.LoadCatalog)
                .ConfigureAwait(false);
            SchemeProfile? scheme = byId
                ? catalog.Schemes.FirstOrDefault(item =>
                    string.Equals(item.Id, schemeNameOrId, StringComparison.OrdinalIgnoreCase))
                : catalog.Schemes.FirstOrDefault(item =>
                    string.Equals(item.SchemeName?.Trim(), schemeNameOrId, StringComparison.OrdinalIgnoreCase));
            string message = scheme is null
                ? (byId ? $"未找到方案标识 {schemeNameOrId}。" : $"未找到方案：{schemeNameOrId}。")
                : string.Empty;
            return (scheme, message);
        }
        catch (Exception ex)
        {
            return (null, $"加载方案失败：{ex.Message}");
        }
    }

    /// <summary>将方案业务的输入参数转换为业务参数字典。</summary>
    private static Dictionary<string, string> ToParameterDictionary(SchemeBusinessStepItem schemeStep)
    {
        Dictionary<string, string> parameters = new(StringComparer.OrdinalIgnoreCase);
        foreach (SchemeBusinessStepParameterItem parameter in schemeStep.InputParameters)
        {
            string name = parameter.Name?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(name) && !parameters.ContainsKey(name))
            {
                parameters[name] = parameter.Value ?? string.Empty;
            }
        }

        return parameters;
    }

    /// <summary>根据执行结果解析界面显示的状态文案。</summary>
    private static string ResolveStatusText(ExecutionResult result, bool isSingleStep)
    {
        if (result.IsSuccess)
        {
            return isSingleStep ? "单步测试通过" : "测试通过";
        }


        return isSingleStep ? "单步测试失败" : "测试失败";
    }

    /// <summary>发布当前实例的方案级执行状态。</summary>
    private void PublishSchemeStatus(string testStatus, string message, bool? isSuccess = null)
    {
        PublishTestStatus(_context.StationName, testStatus, _context.OwnerName, message, isSuccess);
    }

    /// <summary>向事件聚合器发布统一的测试状态消息。</summary>
    private static void PublishTestStatus(
        string stationNo,
        string testStatus,
        string schemeName,
        string message,
        bool? isSuccess = null)
    {
        try
        {
            _eventAggregator?
                .GetEvent<TestExecutionStatusChangedEvent>()
                .Publish(new TestExecutionStatusMessage(
                    stationNo,
                    testStatus,
                    string.Empty,
                    schemeName,
                    string.Empty,
                    message,
                    isSuccess));
        }
        catch
        {
            // 状态发布失败不得中断实际测试执行。
        }
    }

    #endregion
}

#region 方案执行快照模型

/// <summary>描述当前工位方案运行状态的只读快照。</summary>
public sealed record SchemeExecutionSnapshot(
    string StationNo,
    string SchemeName,
    bool IsPaused,
    DateTime StartTime,
    DateTime? EndTime,
    TimeSpan ExecutionTime,
    IReadOnlyList<string> Steps);

#endregion
