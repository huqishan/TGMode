using System;


namespace Shared.Abstractions.Attributes;

/// <summary>
/// 声明业务方法会写入执行上下文的返回值键，供配置界面自动生成返回值行参考；
/// 仅作为编辑参考与取值提示，运行时返回值仍以步骤前后 diff 的实际写入为准。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class BusinessReturnAttribute : Attribute
{
    public BusinessReturnAttribute(string name, string displayName = "")
    {
        Name = name?.Trim() ?? string.Empty;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? Name : displayName.Trim();
    }

    public string Name { get; }

    public string DisplayName { get; }
}
