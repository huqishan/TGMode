using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ControlLibrary.Controls.TestDataTable.Models;

public sealed class TestDataDisplayItem : INotifyPropertyChanged
{
    private string _businessName = string.Empty;
    private string _name = string.Empty;
    private string _testValue = string.Empty;
    private string _judgmentCondition = string.Empty;
    private string _result = string.Empty;
    private string _businessStepElapsedTime = string.Empty;
    private bool _isCurrent;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// 所属业务的名称（业务步骤匹配键）。
    /// </summary>
    public string BusinessName
    {
        get => _businessName;
        set => SetField(ref _businessName, value ?? string.Empty);
    }

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value ?? string.Empty);
    }

    public string TestValue
    {
        get => _testValue;
        set => SetField(ref _testValue, value ?? string.Empty);
    }

    public string JudgmentCondition
    {
        get => _judgmentCondition;
        set => SetField(ref _judgmentCondition, value ?? string.Empty);
    }

    public string Result
    {
        get => _result;
        set => SetField(ref _result, value ?? string.Empty);
    }

    public string BusinessStepElapsedTime
    {
        get => _businessStepElapsedTime;
        set => SetField(ref _businessStepElapsedTime, value ?? string.Empty);
    }

    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetField(ref _isCurrent, value);
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
