using Module.Communication.Configuration;
using Shared.Abstractions.Attributes;
using Shared.Infrastructure.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Module.Business.Services.BusinessOperations;

/// <summary>
/// 业务能力目录，负责从当前应用域已加载程序集中发现带特性的业务方法。
/// </summary>
public static class BusinessOperationCatalog
{
    #region 缓存字段

    /// <summary>
    /// 业务能力缓存锁，保证多线程刷新和读取时只构建一次目录。
    /// </summary>
    private static readonly object _syncRoot = new();

    /// <summary>
    /// 已发现的业务方法注册表；为空时会按需重新扫描。
    /// </summary>
    private static IReadOnlyList<BusinessOperationRegistration>? _registrations;

    #endregion

    #region 查询入口

    /// <summary>
    /// 获取所有已发现的业务设备。
    /// </summary>
    /// <returns>业务设备描述列表。</returns>
    public static IReadOnlyList<BusinessDeviceDescriptor> GetDevices()
    {
        return GetRegistrations()
            .GroupBy(registration => registration.Descriptor.DeviceId, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                BusinessOperationDescriptor descriptor = group.First().Descriptor;
                return new BusinessDeviceDescriptor(
                    descriptor.DeviceId,
                    descriptor.DeviceName,
                    string.Empty);
            })
            .OrderBy(device => device.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// 获取指定设备支持的业务方法。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <returns>该设备支持的业务方法描述列表。</returns>
    public static IReadOnlyList<BusinessOperationDescriptor> GetOperations(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return Array.Empty<BusinessOperationDescriptor>();
        }

        return GetRegistrations()
            .Where(registration => TextEquals(registration.Descriptor.DeviceId, deviceId))
            .Select(registration => registration.Descriptor)
            .OrderBy(operation => operation.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(operation => operation.OperationId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// 查找指定设备上的指定业务方法描述。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <returns>匹配的业务方法描述；找不到时返回空。</returns>
    public static BusinessOperationDescriptor? Find(string deviceId, string operationId)
    {
        return FindRegistration(deviceId, operationId)?.Descriptor;
    }

    /// <summary>
    /// 查找指定设备上的指定业务方法注册信息，供调用器拿到 MethodInfo。
    /// </summary>
    /// <param name="deviceId">设备唯一标识。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <returns>匹配的业务方法注册信息；找不到时返回空。</returns>
    internal static BusinessOperationRegistration? FindRegistration(string deviceId, string operationId)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(operationId))
        {
            return null;
        }

        return GetRegistrations()
            .FirstOrDefault(registration =>
                TextEquals(registration.Descriptor.DeviceId, deviceId) &&
                TextEquals(registration.Descriptor.OperationId, operationId));
    }

    /// <summary>
     /// 清空业务能力缓存，下次读取时重新扫描当前应用域已加载程序集。
     /// </summary>
    public static void Refresh()
    {
        lock (_syncRoot)
        {
            _registrations = null;
        }
    }

    #endregion

    #region 绑定键解析

    /// <summary>
    /// 通信配置目录；用于根据设备名称读取通信类型。
    /// </summary>
    private static readonly string _communicationConfigDirectory =
        Path.Combine(AppContext.BaseDirectory, "Config", "Communication");

    /// <summary>
    /// 根据步骤里的操作对象，获取该对象当前可用的业务方法列表。
    /// </summary>
    /// <param name="operationObject">步骤里显示和保存的操作对象，通常是设备名称。</param>
    /// <param name="storedDeviceId">步骤里历史保存的业务绑定键，可能是设备类型或旧值。</param>
    /// <returns>解析后的业务方法描述列表。</returns>
    public static IReadOnlyList<BusinessOperationDescriptor> GetOperationsForOperationObject(
        string? operationObject,
        string? storedDeviceId = null)
    {
        string deviceId = ResolveCatalogDeviceId(operationObject, storedDeviceId);
        return string.IsNullOrWhiteSpace(deviceId)
            ? Array.Empty<BusinessOperationDescriptor>()
            : GetOperations(deviceId);
    }

    /// <summary>
    /// 根据步骤里的操作对象和方法名，查找匹配的业务方法。
    /// </summary>
    /// <param name="operationObject">步骤里显示和保存的操作对象，通常是设备名称。</param>
    /// <param name="storedDeviceId">步骤里历史保存的业务绑定键。</param>
    /// <param name="operationId">业务方法唯一标识。</param>
    /// <returns>匹配到的业务方法；未找到时返回 <c>null</c>。</returns>
    public static BusinessOperationDescriptor? FindOperationForOperationObject(
        string? operationObject,
        string? storedDeviceId,
        string? operationId)
    {
        string deviceId = ResolveCatalogDeviceId(operationObject, storedDeviceId);
        string normalizedOperationId = Normalize(operationId);
        return string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(normalizedOperationId)
            ? null
            : Find(deviceId, normalizedOperationId);
    }

    /// <summary>
    /// 将步骤里的操作对象解析成业务目录使用的绑定键。
    /// 该返回值通常是业务显式注册的 <c>DeviceId</c>，或某个通信类型名。
    /// 解析顺序如下：
    /// 1. 优先使用已保存的 <c>DeviceId</c>；
    /// 2. 其次尝试直接把操作对象当作业务绑定键；
    /// 3. 若操作对象是通信配置中的设备名称，则继续反查其通信类型并用通信类型作为绑定键。
    /// </summary>
    /// <param name="operationObject">步骤中选中的操作对象，通常是设备名称。</param>
    /// <param name="storedDeviceId">步骤中已保存的业务绑定键。</param>
    /// <returns>最终用于业务目录查询的绑定键。</returns>
    public static string ResolveCatalogDeviceId(string? operationObject, string? storedDeviceId = null)
    {
        string normalizedStoredDeviceId = Normalize(storedDeviceId);
        if (!string.IsNullOrWhiteSpace(normalizedStoredDeviceId) &&
            GetOperations(normalizedStoredDeviceId).Count > 0)
        {
            return normalizedStoredDeviceId;
        }

        string normalizedOperationObject = Normalize(operationObject);
        if (string.IsNullOrWhiteSpace(normalizedOperationObject))
        {
            return normalizedStoredDeviceId;
        }

        if (GetOperations(normalizedOperationObject).Count > 0)
        {
            return normalizedOperationObject;
        }

        if (TryResolveCommunicationDeviceId(normalizedOperationObject, out string communicationDeviceId))
        {
            return communicationDeviceId;
        }

        return !string.IsNullOrWhiteSpace(normalizedStoredDeviceId)
            ? normalizedStoredDeviceId
            : normalizedOperationObject;
    }

    /// <summary>
    /// 根据设备名称在通信配置目录中查找其通信类型。
    /// </summary>
    /// <param name="operationObject">步骤中选中的设备名称。</param>
    /// <param name="communicationType">找到的通信类型。</param>
    /// <returns>找到并成功解析时返回 <c>true</c>。</returns>
    private static bool TryResolveCommunicationDeviceId(string operationObject, out string deviceId)
    {
        deviceId = string.Empty;
        if (string.IsNullOrWhiteSpace(operationObject) || !Directory.Exists(_communicationConfigDirectory))
        {
            return false;
        }

        foreach (string filePath in Directory.EnumerateFiles(_communicationConfigDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(filePath, Encoding.UTF8));
                if (!document.RootElement.TryGetProperty("LocalName", out JsonElement localNameElement) ||
                    !TextEquals(localNameElement.GetString(), operationObject))
                {
                    continue;
                }

                if (!TryReadCommunicationTypeId(document.RootElement, out string typeId))
                {
                    return false;
                }

                if (GetOperations(typeId).Count > 0)
                {
                    deviceId = typeId;
                    return true;
                }

                DeviceCommunicationConfigRegistry registry = DeviceCommunicationConfigRegistry.Default;
                if (!registry.Contains(typeId))
                {
                    return false;
                }

                string runtimeType = registry
                    .Get(typeId)
                    .RuntimeType
                    .ToString();
                if (GetOperations(runtimeType).Count > 0)
                {
                    deviceId = runtimeType;
                    return true;
                }

                return false;
            }
            catch
            {
                // Ignore broken config files and keep fallback behavior.
            }
        }

        return false;
    }

    /// <summary>
    /// 从单个通信配置 JSON 节点中读取通信类型。
    /// 同时兼容数字枚举值和字符串枚举名两种存储方式。
    /// </summary>
    /// <param name="rootElement">通信配置文件根节点。</param>
    /// <param name="communicationType">解析出的通信类型。</param>
    /// <returns>解析成功时返回 <c>true</c>。</returns>
    private static bool TryReadCommunicationTypeId(JsonElement rootElement, out string typeId)
    {
        typeId = string.Empty;
        if (!rootElement.TryGetProperty("TypeId", out JsonElement typeElement) ||
            typeElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        typeId = typeElement.GetString()?.Trim() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(typeId);
    }

    /// <summary>
    /// 规范化文本，统一处理空值和首尾空白。
    /// </summary>
    private static string Normalize(string? value)
    {
        return value?.Trim() ?? string.Empty;
    }

    #endregion

    #region 缓存读取

    /// <summary>
    /// 获取业务方法注册表；首次读取时执行扫描并缓存结果。
    /// </summary>
    /// <returns>业务方法注册表。</returns>
    private static IReadOnlyList<BusinessOperationRegistration> GetRegistrations()
    {
        if (_registrations is not null)
        {
            return _registrations;
        }

        lock (_syncRoot)
        {
            _registrations ??= LoadRegistrations();
            return _registrations;
        }
    }

    #endregion

    #region 业务扫描

    /// <summary>
    /// 扫描所有候选程序集，生成业务方法注册表。
    /// </summary>
    /// <returns>扫描得到的业务方法注册表。</returns>
    private static IReadOnlyList<BusinessOperationRegistration> LoadRegistrations()
    {
        List<BusinessOperationRegistration> registrations = new();
        foreach (Assembly assembly in EnumerateBusinessAssemblies())
        {
            foreach (Type type in GetLoadableTypes(assembly))
            {
                DeviceBusinessAttribute? deviceAttribute = type.GetCustomAttribute<DeviceBusinessAttribute>();
                if (deviceAttribute is null || string.IsNullOrWhiteSpace(deviceAttribute.DeviceId))
                {
                    continue;
                }

                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    BusinessOperationAttribute? operationAttribute = method.GetCustomAttribute<BusinessOperationAttribute>();
                    if (operationAttribute is null)
                    {
                        continue;
                    }

                    // 业务方法约定：实例方法且返回 bool 表示执行结果；违规方法记警告日志并跳过注册。
                    if (method.IsStatic)
                    {
                        Log.Info("BusinessOperationCatalog", "业务扫描",
                            $"业务方法 {type.FullName}.{method.Name} 为静态方法，不符合实例方法约定，已跳过注册。");
                        continue;
                    }

                    if (method.ReturnType != typeof(bool))
                    {
                        Log.Info("BusinessOperationCatalog", "业务扫描",
                            $"业务方法 {type.FullName}.{method.Name} 返回类型 {method.ReturnType.Name} 不符合 bool 约定，已跳过注册。");
                        continue;
                    }

                    string operationId = string.IsNullOrWhiteSpace(operationAttribute.OperationId)
                        ? method.Name
                        : operationAttribute.OperationId;
                    BusinessOperationDescriptor descriptor = new(
                        deviceAttribute.DeviceId,
                        string.IsNullOrWhiteSpace(deviceAttribute.DisplayName) ? deviceAttribute.DeviceId : deviceAttribute.DisplayName,
                        operationId,
                        string.IsNullOrWhiteSpace(operationAttribute.DisplayName) ? operationId : operationAttribute.DisplayName,
                        operationAttribute.Description,
                        GetFriendlyTypeName(UnwrapTaskReturnType(method.ReturnType)),
                        CreateParameterDescriptors(method),
                        CreateReturnDescriptors(method));

                    registrations.Add(new BusinessOperationRegistration(descriptor, type, method));
                }
            }
        }

        return registrations
            .GroupBy(
                registration => $"{registration.Descriptor.DeviceId}\u001F{registration.Descriptor.OperationId}",
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
    }

    /// <summary>
    /// 枚举当前应用域中已加载的业务程序集。
    /// </summary>
    /// <returns>可参与业务扫描的已加载程序集序列。</returns>
    private static IEnumerable<Assembly> EnumerateBusinessAssemblies()
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic))
        {
            if (seen.Add(assembly.FullName ?? assembly.Location))
            {
                yield return assembly;
            }
        }
    }

    /// <summary>
    /// 获取程序集中的可加载类型，兼容部分类型加载失败的程序集。
    /// </summary>
    /// <param name="assembly">待扫描程序集。</param>
    /// <returns>可加载类型序列。</returns>
    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
        catch
        {
            return Array.Empty<Type>();
        }
    }

    #endregion

    #region 描述构建

    /// <summary>
    /// 根据业务方法签名和参数特性生成参数描述。
    /// </summary>
    /// <param name="method">业务方法反射信息。</param>
    /// <returns>业务方法参数描述列表。</returns>
    private static IReadOnlyList<BusinessParameterDescriptor> CreateParameterDescriptors(MethodInfo method)
    {
        return method.GetParameters()
            .Where(parameter => !BusinessOperationInvoker.IsRuntimeParameter(parameter.ParameterType))
            .Select((parameter, index) =>
            {
                BusinessParamAttribute? attribute = parameter.GetCustomAttribute<BusinessParamAttribute>();
                string name = string.IsNullOrWhiteSpace(parameter.Name) ? $"arg{index + 1}" : parameter.Name!;
                string defaultValue = attribute?.DefaultValue ?? string.Empty;
                if (string.IsNullOrWhiteSpace(defaultValue) && parameter.HasDefaultValue && parameter.DefaultValue is not null)
                {
                    defaultValue = Convert.ToString(parameter.DefaultValue, CultureInfo.InvariantCulture) ?? string.Empty;
                }

                string displayName = attribute?.DisplayName ?? string.Empty;
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = name;
                }

                return new BusinessParameterDescriptor(
                    name,
                    displayName,
                    GetFriendlyTypeName(parameter.ParameterType),
                    string.IsNullOrWhiteSpace(attribute?.Description) ? displayName : attribute!.Description,
                    defaultValue,
                    parameter.HasDefaultValue || !string.IsNullOrWhiteSpace(defaultValue) || IsNullable(parameter.ParameterType),
                    index + 1);
            })
            .ToArray();
    }

    /// <summary>
    /// 根据业务方法上的返回值特性生成返回值描述。
    /// </summary>
    /// <param name="method">业务方法反射信息。</param>
    /// <returns>业务方法返回值描述列表。</returns>
    private static IReadOnlyList<BusinessReturnDescriptor> CreateReturnDescriptors(MethodInfo method)
    {
        return method.GetCustomAttributes<BusinessReturnAttribute>()
            .Select((attribute, index) => new BusinessReturnDescriptor(attribute.Name, attribute.DisplayName, index + 1))
            .ToArray();
    }

    #endregion

    #region 类型工具

    /// <summary>
    /// 将 Task 返回类型拆成真实业务返回类型。
    /// </summary>
    /// <param name="returnType">方法声明返回类型。</param>
    /// <returns>去掉 Task 包装后的返回类型。</returns>
    private static Type UnwrapTaskReturnType(Type returnType)
    {
        if (returnType == typeof(Task))
        {
            return typeof(void);
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            return returnType.GetGenericArguments()[0];
        }

        return returnType;
    }

    /// <summary>
    /// 获取适合配置界面展示和保存的类型名称。
    /// </summary>
    /// <param name="type">原始类型。</param>
    /// <returns>友好的类型名称。</returns>
    private static string GetFriendlyTypeName(Type type)
    {
        Type normalizedType = Nullable.GetUnderlyingType(type) ?? type;
        if (normalizedType == typeof(void))
        {
            return "void";
        }

        if (normalizedType == typeof(string))
        {
            return "string";
        }

        if (normalizedType == typeof(int))
        {
            return "int";
        }

        if (normalizedType == typeof(double))
        {
            return "double";
        }

        if (normalizedType == typeof(decimal))
        {
            return "decimal";
        }

        if (normalizedType == typeof(bool))
        {
            return "bool";
        }

        return normalizedType.Name;
    }

    /// <summary>
    /// 判断类型是否允许空值。
    /// </summary>
    /// <param name="type">待判断类型。</param>
    /// <returns>允许空值返回 true，否则返回 false。</returns>
    private static bool IsNullable(Type type)
    {
        return !type.IsValueType || Nullable.GetUnderlyingType(type) is not null;
    }

    #endregion

    #region 通用工具

    /// <summary>
    /// 按忽略大小写和首尾空白的规则比较文本。
    /// </summary>
    /// <param name="left">左侧文本。</param>
    /// <param name="right">右侧文本。</param>
    /// <returns>文本相等返回 true，否则返回 false。</returns>
    private static bool TextEquals(string? left, string? right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}

#region 注册模型

/// <summary>
/// 业务方法注册信息，保存描述信息和真正执行所需的反射信息。
/// </summary>
/// <param name="Descriptor">业务方法描述。</param>
/// <param name="DeclaringType">声明业务方法的类型。</param>
/// <param name="Method">业务方法反射信息。</param>
internal sealed record BusinessOperationRegistration(
    BusinessOperationDescriptor Descriptor,
    Type DeclaringType,
    MethodInfo Method);

#endregion
