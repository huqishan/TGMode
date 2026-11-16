using Module.Business.Business;
using Shared.Abstractions.ICommunication;
using Shared.Infrastructure.Events;
using Shared.Infrastructure.Communication;
using Shared.Infrastructure.Mediator;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

/// <summary>
/// 业务方法统一调用器，负责按 DeviceId 和 OperationId 找到业务方法并完成参数转换。
/// </summary>
public static class BusinessOperationInvoker
{
    #region 服务解析字段

    /// <summary>
    /// 外部注入的服务解析委托，用于创建业务实例和填充运行时参数。
    /// </summary>
    private static Func<Type, object?>? _serviceResolver;

    #endregion

    #region 配置入口

    /// <summary>
    /// 配置服务解析委托。
    /// </summary>
    /// <param name="serviceResolver">根据类型解析服务实例的委托。</param>
    public static void ConfigureServiceResolver(Func<Type, object?> serviceResolver)
    {
        _serviceResolver = serviceResolver ?? throw new ArgumentNullException(nameof(serviceResolver));
    }

    #endregion

    #region 调用入口

    /// <summary>
    /// 判断指定业务方法是否可以被调用。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <returns>业务方法存在返回 true，否则返回 false。</returns>
    public static bool CanInvoke(string deviceId, string operationId)
    {
        return BusinessOperationCatalog.Find(deviceId, operationId) is not null;
    }

    /// <summary>
    /// 调用指定业务方法（脱离执行链的独立调用，如测试）。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <param name="parameters">步骤配置中的参数值，键为业务方法参数名。</param>
    /// <returns>业务方法调用结果。</returns>
    public static async Task<BusinessOperationInvocationResult> InvokeAsync(
        string deviceId,
        string operationId,
        IReadOnlyDictionary<string, string> parameters)
    {
        return await InvokeAsync(deviceId, operationId, parameters, null, null)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// 调用指定业务方法（脱离执行链的独立调用，如测试）。
    /// </summary>
    public static async Task<BusinessOperationInvocationResult> InvokeAsync(
        string deviceId,
        string operationId,
        IReadOnlyDictionary<string, string> parameters,
        string? operationObjectName)
    {
        return await InvokeAsync(deviceId, operationId, parameters, operationObjectName, null)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// 调用指定业务方法：每次调用创建业务实例（构造注入执行上下文），方法返回 bool 表示执行结果，
    /// 业务输出通过基类实例的返回值集合收集，调用失败时仍携带已输出的部分数据。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <param name="parameters">步骤配置中的参数值，键为业务方法参数名。</param>
    /// <param name="operationObjectName">操作对象名称，用于解析当前通信对象。</param>
    /// <param name="context">业务方法执行上下文；为空时使用脱离执行链的独立上下文；取消令牌统一取自该上下文。</param>
    /// <returns>业务方法调用结果。</returns>
    internal static async Task<BusinessOperationInvocationResult> InvokeAsync(
        string deviceId,
        string operationId,
        IReadOnlyDictionary<string, string> parameters,
        string? operationObjectName,
        BusinessExecutionContext? context)
    {
        BusinessOperationRegistration? registration = BusinessOperationCatalog.FindRegistration(deviceId, operationId);
        if (registration is null)
        {
            return BusinessOperationInvocationResult.Failure(
                $"Business operation '{deviceId}.{operationId}' was not found.",
                null);
        }

        BusinessExecutionContext operationContext = context ?? new BusinessExecutionContext();
        object? target = null;
        try
        {
            target = CreateTarget(registration.DeclaringType, operationContext);
            object?[] args = BuildArguments(registration, parameters, operationObjectName, operationContext);
            object? value = registration.Method.Invoke(target, args);
            if (value is Task task)
            {
                await task.ConfigureAwait(false);
                value = task.GetType().IsGenericType
                    ? task.GetType().GetProperty("Result")?.GetValue(task)
                    : null;
            }

            bool businessResult = value is bool matched && matched;
            string? errorMessage = target is BusinessOperationBase businessTarget ? businessTarget.ErrorMessage : null;
            return BusinessOperationInvocationResult.Success(businessResult, errorMessage);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        catch (Exception ex)
        {
            string? errorMessage = target is BusinessOperationBase businessTarget ? businessTarget.ErrorMessage : null;
            return BusinessOperationInvocationResult.Failure(ex.Message, errorMessage);
        }
    }

    #endregion

    #region 参数分类

    /// <summary>
    /// 判断参数是否属于运行时参数；运行时参数不展示在步骤配置中。
    /// </summary>
    /// <param name="parameterType">参数类型。</param>
    /// <returns>运行时参数返回 true，否则返回 false。</returns>
    internal static bool IsRuntimeParameter(Type parameterType)
    {
        return parameterType == typeof(CancellationToken) ||
               parameterType == typeof(IMediator) ||
               parameterType == typeof(IEventAggregator) ||
               IsCommunicationRuntimeParameter(parameterType);
    }

    private static bool IsCommunicationRuntimeParameter(Type parameterType)
    {
        return typeof(ICommunication).IsAssignableFrom(parameterType) ||
               typeof(ICommunicationClientSource).IsAssignableFrom(parameterType) ||
               typeof(IPlcCommunication).IsAssignableFrom(parameterType) ||
               typeof(CommunicationBase).IsAssignableFrom(parameterType);
    }

    #endregion

    #region 实例创建

    /// <summary>
    /// 创建业务类型实例：每次调用通过无参构造新建（业务类无需声明构造函数），
    /// 随后注入执行上下文并按公共可写属性注入解析到的依赖；
    /// 不支持复用容器中已注册的实例，避免跨执行共享状态。
    /// </summary>
    /// <param name="type">业务类型。</param>
    /// <param name="context">当前业务方法执行上下文。</param>
    /// <returns>业务类型实例。</returns>
    private static object CreateTarget(Type type, BusinessExecutionContext context)
    {
        object target = Activator.CreateInstance(type)
            ?? throw new InvalidOperationException(
                $"Cannot create business type '{type.FullName}': no parameterless constructor was found.");

        if (target is BusinessOperationBase businessTarget)
        {
            businessTarget.AttachContext(context);
            InjectProperties(target);
        }

        return target;
    }

    /// <summary>按公共可写属性注入服务解析到的依赖；解析不到的属性保持 null。</summary>
    /// <param name="target">业务类型实例。</param>
    private static void InjectProperties(object target)
    {
        foreach (PropertyInfo property in target
                     .GetType()
                     .GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite)
            {
                continue;
            }

            object? dependency = _serviceResolver?.Invoke(property.PropertyType);
            if (dependency is not null)
            {
                property.SetValue(target, dependency);
            }
        }
    }

    #endregion

    #region 参数构建

    /// <summary>
    /// 构建反射调用所需的参数数组。
    /// </summary>
    /// <param name="registration">业务方法注册信息。</param>
    /// <param name="values">步骤配置中的参数值。</param>
    /// <param name="context">当前业务方法执行上下文；取消令牌从该上下文获取。</param>
    /// <returns>按方法签名顺序排列的参数数组。</returns>
    private static object?[] BuildArguments(
        BusinessOperationRegistration registration,
        IReadOnlyDictionary<string, string> values,
        string? operationObjectName,
        BusinessExecutionContext context)
    {
        Dictionary<string, BusinessParameterDescriptor> descriptorByName = registration.Descriptor.Parameters
            .GroupBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> valueByName = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
            .GroupBy(pair => pair.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Value ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        ParameterInfo[] methodParameters = registration.Method.GetParameters();
        object?[] args = new object?[methodParameters.Length];
        for (int index = 0; index < methodParameters.Length; index++)
        {
            ParameterInfo parameter = methodParameters[index];
            if (parameter.ParameterType == typeof(CancellationToken))
            {
                args[index] = context.CancellationToken;
                continue;
            }

            if (TryResolveCurrentCommunicationParameter(
                    registration,
                    parameter,
                    operationObjectName,
                    out object? currentCommunicationValue))
            {
                args[index] = currentCommunicationValue;
                continue;
            }

            if (IsRuntimeParameter(parameter.ParameterType))
            {
                object? service = _serviceResolver?.Invoke(parameter.ParameterType);
                if (service is null && IsCommunicationRuntimeParameter(parameter.ParameterType))
                {
                    throw new InvalidOperationException(
                        $"Business operation '{registration.Descriptor.DeviceId}.{registration.Descriptor.OperationId}' " +
                        $"requires operation object parameter '{parameter.Name}', but no compatible communication object is available.");
                }

                args[index] = service;
                continue;
            }

            string parameterName = parameter.Name ?? string.Empty;
            string value = valueByName.TryGetValue(parameterName, out string? configuredValue)
                ? configuredValue
                : descriptorByName.TryGetValue(parameterName, out BusinessParameterDescriptor? descriptor)
                    ? descriptor.DefaultValue
                    : string.Empty;

            if (string.IsNullOrWhiteSpace(value) && parameter.HasDefaultValue)
            {
                args[index] = parameter.DefaultValue;
                continue;
            }

            args[index] = ConvertToParameterType(value, parameter.ParameterType);
        }

        return args;
    }

    private static bool TryResolveCurrentCommunicationParameter(
        BusinessOperationRegistration registration,
        ParameterInfo parameter,
        string? operationObjectName,
        out object? value)
    {
        value = null;
        if (!IsCommunicationRuntimeParameter(parameter.ParameterType))
        {
            return false;
        }

        string normalizedName = operationObjectName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return false;
        }

        if (!CommunicationFactory.TryGet(normalizedName, out CommunicationBase runtimeCommunication))
        {
            throw new InvalidOperationException(
                $"Business operation '{registration.Descriptor.DeviceId}.{registration.Descriptor.OperationId}' " +
                $"requires operation object '{normalizedName}', but it is not initialized.");
        }

        if (parameter.ParameterType.IsInstanceOfType(runtimeCommunication))
        {
            value = runtimeCommunication;
            return true;
        }

        throw new InvalidOperationException(
            $"Business operation '{registration.Descriptor.DeviceId}.{registration.Descriptor.OperationId}' " +
            $"requires operation object parameter '{parameter.Name}' of type '{parameter.ParameterType.Name}', " +
            $"but '{normalizedName}' is '{runtimeCommunication.GetType().Name}'.");
    }

    #endregion

    #region 类型转换

    /// <summary>
    /// 将步骤中保存的字符串参数转换成业务方法声明的目标类型。
    /// </summary>
    /// <param name="value">步骤配置中的字符串值。</param>
    /// <param name="targetType">业务方法参数目标类型。</param>
    /// <returns>转换后的参数值。</returns>
    private static object? ConvertToParameterType(string value, Type targetType)
    {
        Type type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (string.IsNullOrWhiteSpace(value) && Nullable.GetUnderlyingType(targetType) is not null)
        {
            return null;
        }

        if (type == typeof(string))
        {
            return value;
        }

        if (type == typeof(int))
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : 0;
        }

        if (type == typeof(double))
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) ? result : 0d;
        }

        if (type == typeof(decimal))
        {
            return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal result) ? result : 0m;
        }

        if (type == typeof(bool))
        {
            if (bool.TryParse(value, out bool result))
            {
                return result;
            }

            return value.Trim() == "1";
        }

        if (type.IsEnum)
        {
            return Enum.TryParse(type, value, true, out object? enumValue)
                ? enumValue
                : Activator.CreateInstance(type);
        }

        if (type == typeof(Guid))
        {
            return Guid.TryParse(value, out Guid result) ? result : Guid.Empty;
        }

        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }

    #endregion
}
