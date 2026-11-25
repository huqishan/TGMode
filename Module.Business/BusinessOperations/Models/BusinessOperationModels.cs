using System.Collections.Generic;

namespace Module.Business.Services.BusinessOperations;

#region 业务描述模型

/// <summary>
/// 业务设备描述，用于步骤编辑器展示可选择的设备或业务对象。
/// </summary>
/// <param name="DeviceId">设备唯一标识，也是步骤配置中保存的设备键。</param>
/// <param name="DisplayName">设备显示名称。</param>
/// <param name="Description">设备说明文本。</param>
public sealed record BusinessDeviceDescriptor(
    string DeviceId,
    string DisplayName,
    string Description);

/// <summary>
/// 业务方法参数描述，用于自动生成步骤参数编辑项。
/// </summary>
/// <param name="Name">参数代码名称，执行时按此名称取值。</param>
/// <param name="DisplayName">参数显示名称。</param>
/// <param name="TypeName">参数类型名称。</param>
/// <param name="Description">参数说明文本。</param>
/// <param name="DefaultValue">参数默认值。</param>
/// <param name="IsOptional">参数是否可选。</param>
/// <param name="Sequence">参数顺序。</param>
public sealed record BusinessParameterDescriptor(
    string Name,
    string DisplayName,
    string TypeName,
    string Description,
    string DefaultValue,
    bool IsOptional,
    int Sequence);

/// <summary>
/// 业务方法返回值描述，来自方法上的 BusinessReturn 特性，供配置界面生成返回值行参考。
/// </summary>
/// <param name="Name">返回值数据键名，与业务方法内 SetValue 写入的键一致。</param>
/// <param name="DisplayName">返回值显示名称。</param>
/// <param name="Sequence">声明顺序号，从 1 开始。</param>
public sealed record BusinessReturnDescriptor(
    string Name,
    string DisplayName,
    int Sequence);

/// <summary>
/// 业务方法描述，用于统一表达“设备支持哪些业务、业务需要哪些参数、返回什么类型”。
/// </summary>
/// <param name="DeviceId">设备唯一标识。</param>
/// <param name="DeviceName">设备显示名称。</param>
/// <param name="OperationId">业务方法唯一标识，也是步骤配置中保存的业务键。</param>
/// <param name="DisplayName">业务方法显示名称。</param>
/// <param name="Description">业务方法说明文本。</param>
/// <param name="ReturnTypeName">返回值类型名称。</param>
/// <param name="Parameters">业务方法参数列表。</param>
/// <param name="Returns">业务方法返回值声明列表。</param>
public sealed record BusinessOperationDescriptor(
    string DeviceId,
    string DeviceName,
    string OperationId,
    string DisplayName,
    string Description,
    string ReturnTypeName,
    IReadOnlyList<BusinessParameterDescriptor> Parameters,
    IReadOnlyList<BusinessReturnDescriptor> Returns);

#endregion
