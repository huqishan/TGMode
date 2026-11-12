using ControlLibrary.Models.MediatorModels.Communication;
using Module.Business.Features.LuaScriptConfiguration.Models;
using Module.Business.Features.SchemeConfiguration.Models;
using Module.Business.Features.StationConfiguration.Models;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Module.Business.Features.BusinessConfiguration.Services;
using Module.Business.Features.BusinessConfiguration.ViewModels.PresentationModels;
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
/// 执行状态通过实例事件通知调用方，调用方负责初始化事件订阅。
/// </summary>
public sealed class BusinessExecutionService
{
    #region 常量与静态运行状态

    /// <summary>执行控制状态的轮询间隔，单位为毫秒。</summary>
    private const int ControlPollingIntervalMilliseconds = 50;

    /// <summary>用于解析命令文本中“{{参数名}}”占位符的正则表达式。</summary>
    private static readonly Regex PlaceholderRegex =
        new(@"\{\{\s*(?<name>[^{}\r\n]+?)\s*\}\}", RegexOptions.Compiled);

    /// <summary>独立业务执行的占用表，以业务名称作为唯一键防止同一业务并发重入。</summary>
    private static readonly ConcurrentDictionary<string, byte> ActiveBusinessExecutions =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>当前异步执行链正在执行的业务执行器，供嵌套业务回调获取外层上下文。</summary>
    private static readonly AsyncLocal<ExecutionContextFrame?> CurrentFrame = new();

    /// <summary>用于向通信模块发送请求的中介器，由组合根在启动时配置。</summary>
    private static IMediator? _mediator;

    /// <summary>配置业务执行所使用的设备通信中介器。</summary>
    public static void ConfigureMediator(IMediator mediator)
    {
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
    }

    #endregion

    #region 实例状态

    /// <summary>编排方提供的暂停、取消闸门；独立执行为空。</summary>
    private readonly ExecutionGate? _gate;

    /// <summary>本次执行的返回值字典；由编排方传入时跨调用共享（流程图跨节点），否则本次执行自建。</summary>
    private readonly Dictionary<string, string> _returnValues;

    /// <summary>步骤开始执行事件。</summary>
    public event EventHandler<BusinessStepExecutionEventArgs>? StepExecuting;

    /// <summary>步骤执行完成事件。</summary>
    public event EventHandler<BusinessStepExecutionEventArgs>? StepExecuted;

    /// <summary>创建独立业务执行实例（无暂停闸门）。</summary>
    public BusinessExecutionService()
        : this(null, null)
    {
    }

    /// <summary>创建业务执行实例。</summary>
    /// <param name="gate">编排方提供的暂停与取消闸门；为空表示独立执行。</param>
    /// <param name="returnValues">跨步骤共享的返回值字典，为空时新建。</param>
    internal BusinessExecutionService(
        ExecutionGate? gate,
        Dictionary<string, string>? returnValues = null)
    {
        _gate = gate;
        _returnValues = returnValues ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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
            return ExecutionResult.CreateFailure("业务名称不能为空。");
        }

        bool isStandalone = _gate is null;
        if (isStandalone && !ActiveBusinessExecutions.TryAdd(normalizedBusinessName, 0))
        {
            return ExecutionResult.CreateFailure($"业务 {normalizedBusinessName} 已在执行中。", normalizedBusinessName);
        }
        // 独立执行不支持外部停止，闸门持有永不取消的令牌。
        ExecutionGate gate = _gate ?? new ExecutionGate(CancellationToken.None);
        IReadOnlyDictionary<string, string> inputParameters = ToParameterMap(parameters);
        ExecutionContextFrame? previousFrame = CurrentFrame.Value;
        CurrentFrame.Value = new ExecutionContextFrame(
            this,
            gate,
            inputParameters,
            Array.Empty<string>());
        try
        {
            IReadOnlyList<WorkStepOperation>? operations = steps;
            if (operations is null)
            {
                operations = await ResolveOperationsAsync(normalizedBusinessName).ConfigureAwait(false);
                if (operations is null)
                {
                    return ExecutionResult.CreateFailure($"未找到业务：{normalizedBusinessName}。", normalizedBusinessName);
                }
            }

            if (operations.Count == 0)
            {
                return ExecutionResult.CreateFailure(
                    $"业务“{normalizedBusinessName}”没有可执行操作。",
                    normalizedBusinessName);
            }

            return await ExecuteOperationsAsync(
                    normalizedBusinessName,
                    operations,
                    inputParameters,
                    gate,
                    _returnValues)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!isStandalone)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return ExecutionResult.CreateCanceled(
                $"业务 {normalizedBusinessName} 执行已取消。",
                normalizedBusinessName);
        }
        catch (Exception ex)
        {
            return ExecutionResult.CreateFailure(
                $"业务 {normalizedBusinessName} 执行失败：{ex.Message}",
                normalizedBusinessName);
        }
        finally
        {
            CurrentFrame.Value = previousFrame;
            if (isStandalone)
            {
                ActiveBusinessExecutions.TryRemove(normalizedBusinessName, out _);
            }
        }
    }

    #endregion

    #region 嵌套业务执行

    /// <summary>按业务名称执行嵌套业务，复用当前执行链的上下文；仅限受控执行过程中调用。</summary>
    internal static Task ExecuteNestedAsync(string businessName)
    {
        ExecutionContextFrame frame = CurrentFrame.Value
            ?? throw new InvalidOperationException("只能在受控的方案或流程图执行过程中调用此业务操作。");

        return frame.Executor.ExecuteNestedCoreAsync(businessName, frame);
    }

    /// <summary>在当前执行链中执行嵌套业务，共享入参和闸门，使用独立的返回值作用域。</summary>
    private async Task ExecuteNestedCoreAsync(string businessName, ExecutionContextFrame frame)
    {
        string normalizedBusinessName = StationExecutionHost.NormalizeRequiredText(businessName);
        if (string.IsNullOrWhiteSpace(normalizedBusinessName))
        {
            throw new ArgumentException("业务名称不能为空。", nameof(businessName));
        }

        if (frame.ActiveNames.Contains(normalizedBusinessName, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"检测到业务递归调用：{normalizedBusinessName}。");
        }

        IReadOnlyList<WorkStepOperation>? operations = await ResolveOperationsAsync(normalizedBusinessName)
            .ConfigureAwait(false);
        if (operations is null)
        {
            throw new InvalidOperationException($"未找到业务：{normalizedBusinessName}。");
        }

        if (operations.Count == 0)
        {
            throw new InvalidOperationException($"业务“{normalizedBusinessName}”没有可执行操作。");
        }

        ExecutionContextFrame? previousFrame = CurrentFrame.Value;
        CurrentFrame.Value = frame.WithActiveName(normalizedBusinessName);
        try
        {
            ExecutionResult result = await ExecuteOperationsAsync(
                    normalizedBusinessName,
                    operations,
                    frame.InputParameters,
                    frame.Gate,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
                .ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"业务“{normalizedBusinessName}”执行失败：{result.Message}");
            }
        }
        finally
        {
            CurrentFrame.Value = previousFrame;
        }
    }

    #endregion

    #region 操作执行

    /// <summary>按顺序执行步骤列表，步骤失败立即返回失败结果。</summary>
    private async Task<ExecutionResult> ExecuteOperationsAsync(
        string businessName,
        IReadOnlyList<WorkStepOperation> operations,
        IReadOnlyDictionary<string, string> inputParameters,
        ExecutionGate gate,
        Dictionary<string, string> returnValues)
    {
        object? lastResult = null;
        for (int index = 0; index < operations.Count; index++)
        {
            await gate.WaitIfPausedAsync().ConfigureAwait(false);
            gate.ThrowIfCancellationRequested();

            WorkStepOperation operation = operations[index];
            int stepNumber = index + 1;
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

            SchemeStepExecutionOutput output;
            try
            {
                output = await ExecuteOperationAsync(gate, operation, inputParameters, returnValues)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                output = SchemeStepExecutionOutput.Failure(ex.Message);
            }

            await ProcessStepResultAsync(gate, operation, returnValues, output).ConfigureAwait(false);

            string message = output.IsSuccess
                ? $"Step {stepNumber} finished: {operation.Summary}."
                : $"Step {stepNumber} failed: {output.Message}";
            RaiseStepExecuted(new BusinessStepExecutionEventArgs(
                businessName,
                operation,
                stepNumber,
                output.IsSuccess,
                message,
                output.Result,
                startTime,
                DateTime.Now));

            if (!output.IsSuccess)
            {
                return ExecutionResult.CreateFailure(message, businessName, output.Result);
            }

            lastResult = output.Result;
        }

        return ExecutionResult.CreateSuccess($"业务 {businessName} 执行完成。", businessName, lastResult);
    }

    /// <summary>步骤执行后统一回写返回值、推送视图数据并执行可控延时。</summary>
    private static async Task ProcessStepResultAsync(
        ExecutionGate context,
        WorkStepOperation operation,
        Dictionary<string, string> returnValues,
        SchemeStepExecutionOutput output)
    {
        string resultText = output.Result?.ToString() ?? string.Empty;
        foreach (var rv in operation.ReturnValues)
        {
            if (!string.IsNullOrWhiteSpace(operation.ReturnValue) &&
                !string.IsNullOrWhiteSpace(rv.ReturnParameterName))
            {
                // 返回值字典与参数下拉框使用同一命名规则，后续步骤可直接按“返回值_返回值键”引用。
                string returnValueName = $"{operation.ReturnValue.Trim()}_{rv.ReturnParameterName.Trim()}";
                returnValues[returnValueName] = resultText;
            }
        }
        
        foreach (var rv in operation.ReturnValues.Where(rv => rv.IsShowView))
        {
            Module.Business.Business.System.SendDataToView(rv.ViewDataName, resultText);
        }

        if (operation.DelayMilliseconds > 0)
        {
            await DelayWithControlAsync(context, operation.DelayMilliseconds).ConfigureAwait(false);
        }
    }

    /// <summary>按操作类型分派到 Lua、判断或业务方法执行分支。</summary>
    private async Task<SchemeStepExecutionOutput> ExecuteOperationAsync(
        ExecutionGate context,
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        return operation.OperationObjectName switch
        {
            "Lua" => ExecuteLua(operation, inputParameters, returnValues),
            "判断" => ExecuteJudge(operation, inputParameters, returnValues),
            _ => await ExecuteBusinessMethodAsync(context, operation, inputParameters, returnValues).ConfigureAwait(false)
        };
    }

    /// <summary>
    /// 执行业务方法：名称对应业务操作目录时走目录调用，其余按设备通信报文发送。
    /// “System”开头的步骤统一按系统业务操作处理。
    /// </summary>
    private async Task<SchemeStepExecutionOutput> ExecuteBusinessMethodAsync(
        ExecutionGate context,
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        string operationObjectName = operation.OperationObjectName?.Trim() ?? string.Empty;
        string operationId = operation.PCommandName?.Trim() ?? string.Empty;
        bool isSystemOperation = string.Equals(operationObjectName, "System", StringComparison.OrdinalIgnoreCase);
        string catalogDeviceId = BusinessOperationBindingResolver.ResolveCatalogDeviceId(operationObjectName);

        if (isSystemOperation || BusinessOperationCatalog.Find(catalogDeviceId, operationId) is not null)
        {
            Dictionary<string, string> parameterValues = ResolveOperationParameterValues(
                operation,
                inputParameters,
                returnValues);
            BusinessOperationInvocationResult result = await BusinessOperationInvoker
                .InvokeAsync(
                    isSystemOperation ? "System" : catalogDeviceId,
                    operationId,
                    parameterValues,
                    string.IsNullOrWhiteSpace(operationObjectName) ? null : operationObjectName,
                    context.CancellationToken)
                .ConfigureAwait(false);

            context.ThrowIfCancellationRequested();

            return result.IsSuccess
                ? SchemeStepExecutionOutput.Success(result.Result)
                : SchemeStepExecutionOutput.Failure(result.Message, result.Result);
        }

        return await ExecuteDeviceOperationAsync(context, operation, inputParameters, returnValues)
            .ConfigureAwait(false);
    }

    /// <summary>将输入参数注入 Lua 脚本前缀，执行脚本并返回脚本结果。</summary>
    private static SchemeStepExecutionOutput ExecuteLua(
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        string parameterAssignments = string.Join(
            Environment.NewLine,
            operation.Parameters
                .OrderBy(parameter => parameter.Num)
                .Where(parameter => !string.IsNullOrWhiteSpace(parameter.ParameterName))
                .Select(parameter =>
                    $"{parameter.ParameterName.Trim()}=\"{ResolveParameterValue(parameter, inputParameters, returnValues)}\""));
        string script = string.IsNullOrEmpty(parameterAssignments)
            ? operation.LuaScript ?? string.Empty
            : $"{parameterAssignments}{Environment.NewLine}{operation.LuaScript}";

        object[] results = new LuaManage().DoString(script);
        if (results.Length == 1 && results[0] is Exception ex)
        {
            return SchemeStepExecutionOutput.Failure(ex.Message, ex);
        }

        string resultText = string.Join(", ", results.Select(item => item?.ToString() ?? string.Empty));
        return SchemeStepExecutionOutput.Success(resultText);
    }

    /// <summary>根据判断操作的关系符和参数计算布尔结果。</summary>
    private static SchemeStepExecutionOutput ExecuteJudge(
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        string relationOperator = operation.PCommandName?.Trim() ?? string.Empty;
        List<string> values = operation.Parameters
            .OrderBy(parameter => parameter.Num)
            .Select(parameter => ResolveParameterValue(parameter, inputParameters, returnValues))
            .ToList();

        string leftValue = GetValue(values, 0);
        string rightValue = GetValue(values, 1);
        if (!TryEvaluateCondition(relationOperator, leftValue, rightValue, out bool result))
        {
            return SchemeStepExecutionOutput.Failure($"无法识别判断关系符“{relationOperator}”。");
        }

        return result
            ? SchemeStepExecutionOutput.Success(true)
            : SchemeStepExecutionOutput.Failure($"Judge method '{relationOperator}' returned false.", false);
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
    private async Task<SchemeStepExecutionOutput> ExecuteDeviceOperationAsync(
        ExecutionGate context,
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        string communicationName = operation.OperationObjectName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(communicationName))
        {
            return SchemeStepExecutionOutput.Failure("Communication name is required.");
        }

        if (_mediator is null)
        {
            return SchemeStepExecutionOutput.Failure("Device communication mediator is not configured.");
        }

        Dictionary<string, string> parameterValues = ResolveOperationParameterValues(
            operation,
            inputParameters,
            returnValues);
        // 命令文本中的“{{参数名}}”按已解析的参数值替换，未匹配的占位符原样保留。
        string message = PlaceholderRegex.Replace(operation.PCommandName ?? string.Empty, match =>
        {
            string name = match.Groups["name"].Value.Trim();
            return parameterValues.TryGetValue(name, out string? value) ? value : match.Value;
        });

        DeviceExecutionActionResult result = await _mediator
            .Send(new SendDeviceDataRequest(communicationName, new SendReceiveModel(message)), context.CancellationToken)
            .ConfigureAwait(false);
        context.ThrowIfCancellationRequested();

        return result.IsSuccess
            ? SchemeStepExecutionOutput.Success(result.Result ?? string.Empty)
            : SchemeStepExecutionOutput.Failure(
                string.IsNullOrWhiteSpace(result.Message)
                    ? $"Communication '{communicationName}' write failed."
                    : result.Message,
                result.Result);
    }

    #endregion

    #region 步骤参数解析

    /// <summary>按参数顺序将步骤操作参数解析为名称到值的字典，重复名称取首个。</summary>
    private static Dictionary<string, string> ResolveOperationParameterValues(
        WorkStepOperation operation,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        return operation.Parameters
            .OrderBy(parameter => parameter.Num)
            .Where(parameter => !string.IsNullOrWhiteSpace(parameter.ParameterName))
            .GroupBy(parameter => parameter.ParameterName.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => ResolveParameterValue(group.First(), inputParameters, returnValues),
                StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>根据参数类型从设置值、业务值、返回值或全局值中解析实际值。</summary>
    private static string ResolveParameterValue(
        InputParameter parameter,
        IReadOnlyDictionary<string, string> inputParameters,
        IReadOnlyDictionary<string, string> returnValues)
    {
        string type = parameter.ParameterType?.Trim() ?? string.Empty;
        string value = parameter.Value?.Trim() ?? string.Empty;

        return type switch
        {
            "设置值" => value,
            // 业务值按“业务参数名”取值，未配置业务参数时回退到输入参数名称。
            "业务值" => inputParameters.TryGetValue(value, out string? configuredValue)
                ? configuredValue
                : parameter.ParameterName?.Trim() ?? string.Empty,
            "返回值" => returnValues.TryGetValue(value, out string? returnValue) ? returnValue : string.Empty,
            "全局值" => string.Empty,
            _ => value
        };
    }

    /// <summary>安全读取指定索引的判断参数，不存在时返回空字符串。</summary>
    private static string GetValue(IReadOnlyList<string> values, int index)
    {
        return index >= 0 && index < values.Count ? values[index] : string.Empty;
    }

    /// <summary>将外部业务参数整合为只读字典，键忽略大小写。</summary>
    private static IReadOnlyDictionary<string, string> ToParameterMap(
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

    /// <summary>执行可响应暂停与取消请求的分段延时。</summary>
    internal static async Task DelayWithControlAsync(ExecutionGate context, int delayMilliseconds)
    {
        int remaining = Math.Max(0, delayMilliseconds);
        while (remaining > 0)
        {
            await context.WaitIfPausedAsync().ConfigureAwait(false);
            context.ThrowIfCancellationRequested();

            int delay = Math.Min(remaining, ControlPollingIntervalMilliseconds);
            await Task.Delay(delay, context.CancellationToken).ConfigureAwait(false);
            remaining -= delay;
        }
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

    /// <summary>当前异步执行链的上下文帧，供嵌套业务复用外层入参、闸门与递归检测。</summary>
    private sealed class ExecutionContextFrame
    {
        /// <summary>创建执行上下文帧。</summary>
        public ExecutionContextFrame(
            BusinessExecutionService executor,
            ExecutionGate gate,
            IReadOnlyDictionary<string, string> inputParameters,
            IReadOnlyList<string> activeNames)
        {
            Executor = executor;
            Gate = gate;
            InputParameters = inputParameters;
            ActiveNames = activeNames;
        }

        /// <summary>获取当前执行器实例。</summary>
        public BusinessExecutionService Executor { get; }

        /// <summary>获取当前执行的暂停与取消闸门。</summary>
        public ExecutionGate Gate { get; }

        /// <summary>获取当前执行的业务参数。</summary>
        public IReadOnlyDictionary<string, string> InputParameters { get; }

        /// <summary>获取当前执行链中正在展开的业务名称。</summary>
        public IReadOnlyList<string> ActiveNames { get; }

        /// <summary>返回追加指定业务名称后的新上下文帧。</summary>
        public ExecutionContextFrame WithActiveName(string businessName)
        {
            return new ExecutionContextFrame(
                Executor,
                Gate,
                InputParameters,
                ActiveNames.Append(businessName).ToArray());
        }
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

/// <summary>单个步骤操作执行后的内部统一输出。</summary>
internal sealed class SchemeStepExecutionOutput
{
    /// <summary>创建步骤执行输出。</summary>
    private SchemeStepExecutionOutput(bool isSuccess, string message, object? result)
    {
        IsSuccess = isSuccess;
        Message = message ?? string.Empty;
        Result = result;
    }

    /// <summary>获取步骤操作是否成功。</summary>
    public bool IsSuccess { get; }

    /// <summary>获取步骤操作结果说明。</summary>
    public string Message { get; }

    /// <summary>获取步骤操作返回值。</summary>
    public object? Result { get; }

    /// <summary>创建成功的步骤执行输出。</summary>
    public static SchemeStepExecutionOutput Success(object? result)
    {
        return new SchemeStepExecutionOutput(true, string.Empty, result);
    }

    /// <summary>创建失败的步骤执行输出。</summary>
    public static SchemeStepExecutionOutput Failure(string message, object? result = null)
    {
        return new SchemeStepExecutionOutput(false, message, result);
    }
}

#endregion
