using ControlLibrary.Models.MediatorModels.Communication;
using Module.Business.Features.BusinessConfiguration.Services;
using Module.Business.Features.BusinessConfiguration.ViewModels.PresentationModels;
using Module.Business.Features.LuaScriptConfiguration.Models;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Module.Business.Features.SchemeConfiguration.Models;
using Module.Business.Features.StationConfiguration.Models;
using Newtonsoft.Json.Linq;
using Shared.Infrastructure.Events;
using Shared.Infrastructure.Lua;
using Shared.Infrastructure.Mediator;
using Shared.Models.Communication;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

/// <summary>
/// 业务执行器：每次执行为独立实例，对外只有唯一开口（业务名称、业务参数、可选的执行步骤列表）。
/// 步骤列表为空时按业务名称加载业务配置中的步骤；不为空时直接执行传入的步骤（流程图节点、单步测试）。
/// 执行状态通过实例事件通知调用方，调用方负责初始化事件订阅；入参与返回值统一由执行上下文承载。
/// 嵌套业务（操作对象“业务”）在步骤层特判拦截，直接以业务名展开执行。
/// </summary>
public sealed class BusinessExecutionService
{
    #region 常量与静态运行状态

    /// <summary>用于解析命令文本中“{{参数名}}”占位符的正则表达式。</summary>
    private static readonly Regex PlaceholderRegex =
        new(@"\{\{\s*(?<name>[^{}\r\n]+?)\s*\}\}", RegexOptions.Compiled);

    /// <summary>独立业务执行的占用表，以业务名称作为唯一键防止同一业务并发重入。</summary>
    private static readonly ConcurrentDictionary<string, byte> ActiveBusinessExecutions =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>用于向通信模块发送请求的中介器，由组合根在启动时配置。</summary>
    private static IMediator? _mediator;

    /// <summary>用于推送视图数据的消息通道，由组合根在启动时配置。</summary>
    private static IEventAggregator? _eventAggregator;

    /// <summary>配置业务执行所使用的设备通信中介器。</summary>
    public static void ConfigureMediator(IMediator mediator)
    {
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
    }

    /// <summary>配置业务执行推送视图数据所使用的事件聚合器。</summary>
    public static void ConfigureEventAggregator(IEventAggregator eventAggregator)
    {
        _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));
    }

    #endregion

    #region 实例状态

    /// <summary>编排方提供的暂停、取消上下文；独立执行为空。</summary>
    private BusinessExecutionContext? _Context;

    /// <summary>步骤开始执行事件。</summary>
    public event EventHandler<BusinessStepExecutionEventArgs>? StepExecuting;

    /// <summary>步骤执行完成事件。</summary>
    public event EventHandler<BusinessStepExecutionEventArgs>? StepExecuted;

    /// <summary>创建业务执行实例。</summary>
    /// <param name="context">编排方提供的暂停与取消上下文；为空表示独立执行。</param>
    internal BusinessExecutionService(BusinessExecutionContext? context)
    {
        // 独立执行不支持外部停止，上下文持有永不取消的令牌。
        _Context = context ?? new BusinessExecutionContext();
    }

    #endregion

    #region 唯一开口

    /// <summary>
    /// 执行业务。步骤列表为空时按业务名称加载业务配置中的步骤，否则直接执行传入的步骤。
    /// 独立执行模式按业务名称互斥；编排模式复用调用方的暂停、取消与返回值。
    /// </summary>
    /// <param name="businessName">业务配置名称。</param>
    /// <param name="parameters">业务参数字典，参数名对应业务值名称。</param>
    /// <param name="steps">待执行的步骤列表，允许为空。</param>
    /// <returns>业务执行结果。</returns>
    public async Task<ExecutionResult> ExecuteAsync(
        string businessName,
        IReadOnlyDictionary<string, string>? parameters = null,
        IReadOnlyList<WorkStepOperation>? steps = null)
    {
        string normalizedBusinessName = StationExecutionHost.NormalizeRequiredText(businessName);
        if (string.IsNullOrWhiteSpace(normalizedBusinessName))
        {
            return ExecutionResult.Failure("业务名称不能为空。");
        }

        if (!ActiveBusinessExecutions.TryAdd(normalizedBusinessName, 0))
        {
            return ExecutionResult.Failure($"业务 {normalizedBusinessName} 已在执行中。");
        }

        // 入参写入上下文：独立执行即本次调用参数，编排执行为本次业务数据集合。
        _Context.ResetDatas(ToParameterMap(parameters));
        try
        {
            IReadOnlyList<WorkStepOperation>? operations = steps;
            if (operations is null)
            {
                operations = await ResolveOperationsAsync(normalizedBusinessName).ConfigureAwait(false);
                if (operations is null)
                {
                    return ExecutionResult.Failure($"未找到业务：{normalizedBusinessName}。");
                }
            }

            if (operations.Count == 0)
            {
                return ExecutionResult.Failure($"业务“{normalizedBusinessName}”没有可执行操作。");
            }

            return await ExecuteOperationsAsync(
                    normalizedBusinessName,
                    operations)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ExecutionResult.Canceled($"业务 {normalizedBusinessName} 执行已取消。");
        }
        catch (Exception ex)
        {
            return ExecutionResult.Failure($"业务 {normalizedBusinessName} 执行失败：{ex.Message}");
        }
        finally
        {
            ActiveBusinessExecutions.TryRemove(normalizedBusinessName, out _);
        }
    }

    #endregion

    #region 操作执行

    /// <summary>
    /// 按顺序执行步骤列表。启用条件执行的步骤先求值，条件不满足时跳过；
    /// 步骤 NG 且配置了 NG 跳转时改写执行游标转到目标步骤，找不到目标按失败终止。
    /// </summary>
    private async Task<ExecutionResult> ExecuteOperationsAsync(
        string businessName,
        IReadOnlyList<WorkStepOperation> operations)
    {
        for (int index = 0; index < operations.Count; index++)
        {
            await _Context.WaitIfPausedAsync().ConfigureAwait(false);
            _Context.ThrowIfCancellationRequested();

            WorkStepOperation operation = operations[index];
            int stepNumber = index + 1;
            ConditionExecution condition = operation.ConditionExecution ?? new ConditionExecution();

            // 条件执行：启用时先求值，条件不满足跳过本步骤（不触发执行事件）。
            if (condition.IsEnabled)
            {
                string leftValue = _Context.GetValue(condition.LeftParameterType, condition.LeftValue);
                string rightValue = _Context.GetValue(condition.RightParameterType, condition.RightValue);
                if (!TryEvaluateCondition(condition.RelationOperator, leftValue, rightValue, out bool conditionMet))
                {
                    string invalidMessage = $"Step {stepNumber} failed: 条件执行关系符“{condition.RelationOperator}”无效。";
                    _Context.AddLog(invalidMessage);
                    return ExecutionResult.Failure(invalidMessage);
                }

                if (!conditionMet)
                {
                    if (condition.IsNgJumpEnabled)
                    {
                        if (TryFindOperationIndexById(operations, condition.NgJumpStepId, out int jumpIndex))
                        {
                            _Context.AddLog($"Step【{stepNumber}】，判断NG 跳转到步骤 {jumpIndex + 1}。");
                            index = jumpIndex - 1;
                            continue;
                        }

                        // NG 跳转目标不存在时按失败处理，不再沿原失败路径继续。
                        string missingTargetMessage = $"Step【{stepNumber}】，判断NG 跳转目标“{condition.NgJumpStepId}”不存在。";
                        _Context.AddLog(missingTargetMessage);
                        return ExecutionResult.Failure(missingTargetMessage);
                    }
                    else
                    {
                        _Context.AddLog($"Step {stepNumber} skipped: 条件不满足，跳过 {operation.Summary}。");
                        continue;
                    }

                }
            }

            // 步骤前快照：用于 diff 出本步骤新增的数据。
            Dictionary<string, string> datasBefore = new(_Context.Datas, StringComparer.OrdinalIgnoreCase);

            DateTime startTime = DateTime.Now;
            RaiseStepExecuting(new BusinessStepExecutionEventArgs(
                businessName,
                operation,
                stepNumber,
                null,
                "Step is executing.",
                null,
                startTime,
                null));

            ExecutionResult output;
            try
            {
                output = await ExecuteOperationAsync(operation)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                output = ExecutionResult.Failure(ex.Message);
            }

            if (operation.DelayMilliseconds > 0)
            {
                await _Context.DelayWithControlAsync(operation.DelayMilliseconds).ConfigureAwait(false);
            }

            // 步骤后 diff：本步骤新增的数据即该步骤返回值，新增键统一为“返回值集合名_数据键”。
            Dictionary<string, string> stepReturnValues = CollectStepReturnValues(operation, datasBefore);
            ProcessStepResult(operation, output, stepReturnValues);

            string message = output.IsSuccess
                ? $"Step {stepNumber} finished: {operation.Summary}."
                : $"Step {stepNumber} failed: {output.Message}";
            RaiseStepExecuted(new BusinessStepExecutionEventArgs(
                businessName,
                operation,
                stepNumber,
                output.IsSuccess,
                message,
                stepReturnValues,
                startTime,
                DateTime.Now));

            if (!output.IsSuccess)
            {
                return ExecutionResult.Failure(message);
            }
        }

        return ExecutionResult.Success($"业务 {businessName} 执行完成。");
    }

    /// <summary>按步骤 Id 查找 NG 跳转目标位置；目标不存在时返回 false。</summary>
    private bool TryFindOperationIndexById(
        IReadOnlyList<WorkStepOperation> operations,
        string? jumpStepId,
        out int jumpIndex)
    {
        string targetId = jumpStepId?.Trim() ?? string.Empty;
        for (int i = 0; i < operations.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(targetId) &&
                string.Equals(operations[i].Id?.Trim(), targetId, StringComparison.OrdinalIgnoreCase))
            {
                jumpIndex = i;
                return true;
            }
        }

        jumpIndex = -1;
        return false;
    }

    /// <summary>推送配置为显示视图的返回值；取不到本步骤返回值时回退步骤消息。</summary>
    private void ProcessStepResult(
        WorkStepOperation operation,
        ExecutionResult output,
        IReadOnlyDictionary<string, string> stepReturnValues)
    {
        foreach (ReturnValue returnValue in operation.ReturnValues.Where(returnValue => returnValue.IsShowView))
        {
            if (string.IsNullOrWhiteSpace(returnValue.ViewDataName))
            {
                continue;
            }

            _eventAggregator?.GetEvent<Module.Business.Business.SystemBusiness.MessageShowView>().Publish(
                new Module.Business.Business.SystemBusiness.MessageShowView
                {
                    Name = returnValue.ViewDataName,
                    Value = ResolveStepReturnValue(operation, returnValue, stepReturnValues, output)
                });
        }
    }

    /// <summary>
    /// 比较步骤前快照与当前上下文数据，返回本步骤新增的数据（键统一为“返回值集合名_数据键”），
    /// 并把上下文中的新增键同步规范为该形态，原键不再保留，后续步骤按返回值候选引用。
    /// </summary>
    private Dictionary<string, string> CollectStepReturnValues(
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> datasBefore)
    {
        // 与嵌套业务合并、编辑器返回值引用保持同一前缀约定：集合名为空时使用“_”。
        string prefix = string.IsNullOrWhiteSpace(operation.ReturnValue)
            ? "_"
            : $"{operation.ReturnValue.Trim()}_";

        Dictionary<string, string> normalizedDatas = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> stepReturnValues = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> pair in _Context.Datas)
        {
            bool isNewKey = !datasBefore.ContainsKey(pair.Key);
            string key = isNewKey && !pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? prefix + pair.Key
                : pair.Key;
            normalizedDatas[key] = pair.Value;
            if (isNewKey)
            {
                stepReturnValues[key] = pair.Value;
            }
        }

        _Context.ResetDatas(normalizedDatas);
        return stepReturnValues;
    }

    /// <summary>按“返回值集合名_返回参数名”优先、裸返回参数名其次的顺序取本步骤返回值，均未命中时回退步骤消息。</summary>
    private static string ResolveStepReturnValue(
        WorkStepOperation operation,
        ReturnValue returnValue,
        IReadOnlyDictionary<string, string> stepReturnValues,
        ExecutionResult output)
    {
        string parameterName = returnValue.ReturnParameterName?.Trim() ?? string.Empty;
        string collectionName = operation.ReturnValue?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(collectionName) &&
            !string.IsNullOrWhiteSpace(parameterName) &&
            stepReturnValues.TryGetValue($"{collectionName}_{parameterName}", out string? prefixedValue))
        {
            return prefixedValue;
        }

        if (!string.IsNullOrWhiteSpace(parameterName) &&
            stepReturnValues.TryGetValue(parameterName, out string? value))
        {
            return value;
        }

        return output.Message;
    }

    /// <summary>按操作类型分派：嵌套业务、Lua、判断或业务方法执行分支。</summary>
    private async Task<ExecutionResult> ExecuteOperationAsync(
        WorkStepOperation operation)
    {
        return operation.OperationObjectName switch
        {
            "Lua" => ExecuteLua(operation),
            "判断" => ExecuteJudge(operation),
            "业务" => await ExecuteNestedBusinessAsync(operation).ConfigureAwait(false),
            _ => await ExecuteBusinessMethodAsync(operation).ConfigureAwait(false)
        };
    }

    /// <summary>
    /// 执行嵌套业务：以独立的入参副本与返回值作用域运行目标业务，
    /// 结束后按“嵌套步骤返回值名_内部返回值键”把内部返回值合并回外层。
    /// </summary>
    private async Task<ExecutionResult> ExecuteNestedBusinessAsync(
        WorkStepOperation operation)
    {
        string businessName = operation.PCommandName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(businessName))
        {
            return ExecutionResult.Failure("嵌套业务步骤未配置业务名称。");
        }

        IReadOnlyList<WorkStepOperation>? operations = await ResolveOperationsAsync(businessName)
            .ConfigureAwait(false);
        if (operations is null)
        {
            return ExecutionResult.Failure($"未找到业务：{businessName}。");
        }

        if (operations.Count == 0)
        {
            return ExecutionResult.Failure($"业务“{businessName}”没有可执行操作。");
        }

        // 上下文切换到嵌套作用域：入参为嵌套步骤配置的输入参数（在外层作用域完成解析），返回值为全新字典。
        Dictionary<string, string> previousDatas = new(_Context.Datas, StringComparer.OrdinalIgnoreCase);
        _Context.ResetDatas(ResolveOperationParameterValues(operation));
        _Context.AddLog($"开始执行嵌套业务：{businessName}。");
        try
        {
            ExecutionResult result = await ExecuteOperationsAsync(
                    businessName,
                    operations)
                .ConfigureAwait(false);
            _Context.AddLog(result.IsSuccess
                ? $"嵌套业务 {businessName} 执行完成。"
                : $"嵌套业务 {businessName} 执行失败：{result.Message}");
            return result.IsSuccess
                ? ExecutionResult.Success(string.Empty)
                : ExecutionResult.Failure(result.Message);
        }
        finally
        {
            // 无论成败都把嵌套内部返回值合并回外层（保留现场），再恢复外层作用域。
            string prefix = string.IsNullOrWhiteSpace(operation.ReturnValue) ? "_" : $"{operation.ReturnValue.Trim()}_";
            foreach (KeyValuePair<string, string> returnValue in _Context.Datas)
            {
                previousDatas[prefix + returnValue.Key] = returnValue.Value;
            }

            _Context.ResetDatas(previousDatas);
        }
    }

    /// <summary>
    /// 执行业务方法：名称对应业务操作目录时走目录调用，其余按设备通信报文发送。
    /// “System”开头的步骤统一按系统业务操作处理。
    /// </summary>
    private async Task<ExecutionResult> ExecuteBusinessMethodAsync(
        WorkStepOperation operation)
    {
        string operationObjectName = operation.OperationObjectName?.Trim() ?? string.Empty;
        string operationId = operation.PCommandName?.Trim() ?? string.Empty;
        bool isSystemOperation = string.Equals(operationObjectName, "System", StringComparison.OrdinalIgnoreCase);
        string catalogDeviceId = BusinessOperationBindingResolver.ResolveCatalogDeviceId(operationObjectName);

        if (isSystemOperation || BusinessOperationCatalog.Find(catalogDeviceId, operationId) is not null)
        {
            Dictionary<string, string> parameterValues = ResolveOperationParameterValues(operation);
            ExecutionResult result = await BusinessOperationInvoker
                .InvokeAsync(
                    isSystemOperation ? "System" : catalogDeviceId,
                    operationId,
                    parameterValues,
                    string.IsNullOrWhiteSpace(operationObjectName) ? null : operationObjectName,
                    _Context)
                .ConfigureAwait(false);

            _Context.ThrowIfCancellationRequested();

            // 业务返回值已由业务方法直接写入上下文 Datas，此处不再做前缀合并；
            // 业务方法返回 false 或调用异常已在 Invoker 内归一为失败结果。
            return result;
        }

        return await ExecuteDeviceOperationAsync(operation)
            .ConfigureAwait(false);
    }

    /// <summary>将输入参数注入 Lua 脚本前缀，执行脚本并返回脚本结果。</summary>
    private ExecutionResult ExecuteLua(
        WorkStepOperation operation)
    {
        string parameterAssignments = string.Join(
            Environment.NewLine,
            operation.Parameters
                .OrderBy(parameter => parameter.Num)
                .Where(parameter => !string.IsNullOrWhiteSpace(parameter.ParameterName))
                .Select(parameter =>
                    $"{parameter.ParameterName.Trim()}=\"{_Context.GetValue(parameter.ParameterType, parameter.Value)}\""));
        string script = string.IsNullOrEmpty(parameterAssignments)
            ? operation.LuaScript ?? string.Empty
            : $"{parameterAssignments}{Environment.NewLine}{operation.LuaScript}";

        object[] results = new LuaManage().DoString(script);
        if (results.Length == 1 && results[0] is Exception ex)
        {
            return ExecutionResult.Failure(ex.Message);
        }

        // 脚本返回 table 时（LuaManage 已把 LuaTable 转为键值字典）按键值对写入数据字典：
        // 步骤后 diff 会把新增键自动规范化为“返回值集合名_键”，供后续步骤按“返回值”类型引用。
        foreach (object scriptResult in results)
        {
            if (scriptResult is not Dictionary<string, object?> table)
            {
                _Context.SetValue("Data", scriptResult?.ToString() ?? string.Empty);
                continue;
            }

            foreach (KeyValuePair<string, object?> pair in table)
            {
                _Context.SetValue(pair.Key, pair.Value?.ToString() ?? string.Empty);
            }
        }

        string resultText = string.Join(", ", results.Select(item => item switch
        {
            Dictionary<string, object?> table => string.Join(
                ", ",
                table.Select(pair => $"{pair.Key}={pair.Value?.ToString() ?? string.Empty}")),
            _ => item?.ToString() ?? string.Empty
        }));
        return ExecutionResult.Success(resultText);
    }

    /// <summary>根据判断操作的关系符和参数计算布尔结果。</summary>
    private ExecutionResult ExecuteJudge(
        WorkStepOperation operation)
    {
        string leftValue = _Context.GetValue(operation.ConditionExecution.LeftParameterType, operation.ConditionExecution.LeftValue);
        string rightValue = _Context.GetValue(operation.ConditionExecution.RightParameterType, operation.ConditionExecution.RightValue);

        string relationOperator = operation.ConditionExecution.RelationOperator?.Trim() ?? string.Empty;
        if (!TryEvaluateCondition(relationOperator, leftValue, rightValue, out bool result))
        {
            return ExecutionResult.Failure($"无法识别判断关系符“{relationOperator}”。");
        }

        return result
            ? ExecutionResult.Success(string.Empty)
            : ExecutionResult.Failure(string.Empty);
    }

    #endregion

    #region 判断条件求值

    /// <summary>
    /// 按统一关系符计算条件结果；关系符与条件执行界面提供的固定集合一致。
    /// 关系符集合只在此处维护一份，返回空值表示不受支持。
    /// </summary>
    /// <param name="relationOperator">关系符。</param>
    /// <param name="leftValue">左侧比较值。</param>
    /// <param name="rightValue">右侧比较值；区间符号时使用“~”分隔上下界，名单符号时使用分隔名单。</param>
    /// <param name="result">求值结果；关系符不受支持时为 false。</param>
    /// <returns>关系符受支持时返回 true。</returns>
    internal static bool TryEvaluateCondition(
        string relationOperator,
        string leftValue,
        string rightValue,
        out bool result)
    {
        bool? matched = (relationOperator?.Trim() ?? string.Empty) switch
        {
            "NA" => true,
            "=" => TextEquals(leftValue, rightValue),
            "≠" => !TextEquals(leftValue, rightValue),
            ">" => CompareNumbers(leftValue, rightValue) > 0,
            "≥" => CompareNumbers(leftValue, rightValue) >= 0,
            "<" => CompareNumbers(leftValue, rightValue) < 0,
            "≤" => CompareNumbers(leftValue, rightValue) <= 0,
            "＜{0}＜" => IsValueInRange(leftValue, rightValue, includeBoundary: false),
            "≤{0}≤" => IsValueInRange(leftValue, rightValue, includeBoundary: true),
            "()" => leftValue.IndexOf(rightValue, StringComparison.OrdinalIgnoreCase) >= 0,
            "!()" => leftValue.IndexOf(rightValue, StringComparison.OrdinalIgnoreCase) < 0,
            "黑名单" => !IsValueInList(leftValue, rightValue),
            "白名单" => IsValueInList(leftValue, rightValue),
            _ => null
        };

        result = matched ?? false;
        return matched.HasValue;
    }

    /// <summary>判断数值是否位于使用“~”分隔的区间内。</summary>
    private static bool IsValueInRange(string value, string range, bool includeBoundary)
    {
        string[] boundaries = range.Split('~', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (boundaries.Length != 2)
        {
            return false;
        }

        int lowerComparison = CompareNumbers(value, boundaries[0]);
        int upperComparison = CompareNumbers(value, boundaries[1]);
        return includeBoundary
            ? lowerComparison >= 0 && upperComparison <= 0
            : lowerComparison > 0 && upperComparison < 0;
    }

    /// <summary>判断目标值是否存在于使用逗号、分号或竖线分隔的名单中。</summary>
    private static bool IsValueInList(string value, string configuredList)
    {
        return configuredList
            .Split(new[] { ',', '，', ';', '；', '|' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(item => TextEquals(value, item));
    }

    /// <summary>将两个文本按十进制数值进行比较。</summary>
    private static int CompareNumbers(string left, string right)
    {
        decimal leftValue = decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal parsedLeft)
            ? parsedLeft
            : 0m;
        decimal rightValue = decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal parsedRight)
            ? parsedRight
            : 0m;
        return leftValue.CompareTo(rightValue);
    }

    /// <summary>忽略首尾空白和大小写比较两个文本。</summary>
    private static bool TextEquals(string? left, string? right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region 设备通信操作

    /// <summary>构建设备报文并通过通信中介器执行设备读写操作。</summary>
    private async Task<ExecutionResult> ExecuteDeviceOperationAsync(
        WorkStepOperation operation)
    {
        string communicationName = operation.OperationObjectName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(communicationName))
        {
            return ExecutionResult.Failure("Communication name is required.");
        }

        if (_mediator is null)
        {
            return ExecutionResult.Failure("Device communication mediator is not configured.");
        }

        Dictionary<string, string> parameterValues = ResolveOperationParameterValues(operation);
        // 命令文本中的“{{参数名}}”按已解析的参数值替换，未匹配的占位符原样保留。
        string message = PlaceholderRegex.Replace(operation.PCommandName ?? string.Empty, match =>
        {
            string name = match.Groups["name"].Value.Trim();
            return parameterValues.TryGetValue(name, out string? value) ? value : match.Value;
        });

        DeviceExecutionActionResult result = await _mediator
            .Send(new SendDeviceDataRequest(communicationName, new SendReceiveModel(message)), _Context.CancellationToken)
            .ConfigureAwait(false);
        _Context.ThrowIfCancellationRequested();

        return result.IsSuccess
            ? ExecutionResult.Success(result.Result?.ToString() ?? string.Empty)
            : ExecutionResult.Failure(
                string.IsNullOrWhiteSpace(result.Message)
                    ? $"Communication '{communicationName}' write failed."
                    : result.Message);
    }

    #endregion

    #region 步骤参数解析

    /// <summary>按参数顺序将步骤操作参数解析为名称到值的字典，重复名称取首个。</summary>
    private Dictionary<string, string> ResolveOperationParameterValues(
        WorkStepOperation operation)
    {
        return ResolveOperationParameterValues(_Context, operation);
    }

    /// <summary>
    /// 在指定上下文作用域解析步骤输入参数；供流程图节点等调用方在数据字典被重置前完成预解析。
    /// </summary>
    internal static Dictionary<string, string> ResolveOperationParameterValues(
        BusinessExecutionContext context,
        WorkStepOperation operation)
    {
        return operation.Parameters
            .OrderBy(parameter => parameter.Num)
            .Where(parameter => !string.IsNullOrWhiteSpace(parameter.ParameterName))
            .GroupBy(parameter => parameter.ParameterName.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => context.GetValue(group.First().ParameterType, group.First().Value),
                StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 解析流程图节点步骤的入参与条件值：输入参数按当前作用域解析；
    /// 条件执行配置中“返回值/业务值”类型的左右值快照当前数据，键沿用左右值文本，
    /// 保证执行器重置数据字典后的内部求值仍能按同名键命中。
    /// </summary>
    internal static Dictionary<string, string> ResolveNodeParameterValues(
        BusinessExecutionContext context,
        WorkStepOperation operation)
    {
        Dictionary<string, string> parameterValues = ResolveOperationParameterValues(context, operation);
        ConditionExecution? condition = operation.ConditionExecution;
        if (condition is not null)
        {
            AppendContextSnapshotValue(parameterValues, context, condition.LeftParameterType, condition.LeftValue);
            AppendContextSnapshotValue(parameterValues, context, condition.RightParameterType, condition.RightValue);
        }

        return parameterValues;
    }

    /// <summary>仅对引用上下文数据的类型写入快照键；配置值等字面类型由内部求值直接取原文，不写入字典。</summary>
    private static void AppendContextSnapshotValue(
        Dictionary<string, string> target,
        BusinessExecutionContext context,
        string? parameterType,
        string? name)
    {
        string type = parameterType?.Trim() ?? string.Empty;
        string key = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        if (type is "返回值" or "业务值")
        {
            target[key] = context.GetValue(type, key);
        }
    }

    /// <summary>将外部业务参数整合为字典，键忽略大小写。</summary>
    private static Dictionary<string, string> ToParameterMap(
        IReadOnlyDictionary<string, string>? parameters)
    {
        Dictionary<string, string> normalized = new(StringComparer.OrdinalIgnoreCase);
        if (parameters is null)
        {
            return normalized;
        }

        foreach (KeyValuePair<string, string> parameter in parameters)
        {
            string name = parameter.Key?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) || normalized.ContainsKey(name))
            {
                continue;
            }

            normalized[name] = parameter.Value ?? string.Empty;
        }

        return normalized;
    }

    #endregion

    #region 配置加载与执行控制工具

    /// <summary>按名称加载业务配置的操作列表；未找到返回空。</summary>
    private async Task<IReadOnlyList<WorkStepOperation>?> ResolveOperationsAsync(string businessName)
    {
        IReadOnlyCollection<BusinessProfile> configuredWorkSteps =
            await Task.Run(BusinessConfigurationStore.Load).ConfigureAwait(false);

        return configuredWorkSteps
            .FirstOrDefault(item => string.Equals(item.Name?.Trim(), businessName, StringComparison.OrdinalIgnoreCase))
            ?.Operations;
    }

    /// <summary>触发步骤开始执行事件。</summary>
    private void RaiseStepExecuting(BusinessStepExecutionEventArgs args)
    {
        StepExecuting?.Invoke(this, args);
    }

    /// <summary>触发步骤执行完成事件。</summary>
    private void RaiseStepExecuted(BusinessStepExecutionEventArgs args)
    {
        StepExecuted?.Invoke(this, args);
    }

    #endregion
}

#region 业务执行事件与内部输出模型

/// <summary>步骤执行事件参数。</summary>
public sealed class BusinessStepExecutionEventArgs : EventArgs
{
    /// <summary>创建步骤执行事件参数。</summary>
    public BusinessStepExecutionEventArgs(
        string businessName,
        WorkStepOperation operation,
        int stepIndex,
        bool? isSuccess,
        string message,
        object? result,
        DateTime startTime,
        DateTime? endTime)
    {
        BusinessName = businessName ?? string.Empty;
        Operation = operation;
        StepIndex = stepIndex;
        IsSuccess = isSuccess;
        Message = message ?? string.Empty;
        Result = result;
        StartTime = startTime;
        EndTime = endTime;
        ExecutionTime = endTime.HasValue ? endTime.Value - startTime : null;
    }

    /// <summary>获取业务名称。</summary>
    public string BusinessName { get; }

    /// <summary>获取当前步骤操作。</summary>
    public WorkStepOperation Operation { get; }

    /// <summary>获取步骤序号，从 1 开始。</summary>
    public int StepIndex { get; }

    /// <summary>获取执行是否成功；执行前事件为空。</summary>
    public bool? IsSuccess { get; }

    /// <summary>获取执行状态消息。</summary>
    public string Message { get; }

    /// <summary>获取步骤返回值。</summary>
    public object? Result { get; }

    /// <summary>获取开始时间。</summary>
    public DateTime StartTime { get; }

    /// <summary>获取结束时间；执行前事件为空。</summary>
    public DateTime? EndTime { get; }

    /// <summary>获取本次执行耗时。</summary>
    public TimeSpan? ExecutionTime { get; }
}

#endregion
