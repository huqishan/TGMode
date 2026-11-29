using System;
using System.Collections.Generic;
using System.Windows.Media;
using ControlLibrary;

namespace Module.StationTest.Features.ViewModels.PresentationModels;

/// <summary>
/// 单工位测试步骤 / 数据行模型：工位面板的测试数据表与底部「步骤信息」表共享同一份每工位独立数据。
/// </summary>
public sealed class StationTestStepModel : ViewModelBase
{
    #region 状态画刷

    /// <summary>结果状态颜色：PASS 绿 / FAIL 红 / 执行中蓝 / 未执行灰。</summary>
    public Brush StatusBrush => Status switch
    {
        "PASS" => StationBrushes.Get("#3DDC84"),
        "FAIL" => StationBrushes.Get("#FF6B6B"),
        "执行中" => StationBrushes.Get("#38BDF8"),
        _ => StationBrushes.Get("#8A93A6")
    };

    #endregion

    #region 序号

    private int _index;

    /// <summary>步骤序号（从 1 开始），删除步骤后自动重排。</summary>
    public int Index
    {
        get => _index;
        set => SetField(ref _index, value);
    }

    #endregion

    #region 步骤名称

    private string _name = string.Empty;

    /// <summary>步骤名称。</summary>
    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    #endregion

    #region 分组

    private string _group = string.Empty;

    /// <summary>步骤所属分组（上电检测 / 充电回路 / 主正回路）。</summary>
    public string Group
    {
        get => _group;
        set => SetField(ref _group, value);
    }

    #endregion

    #region 类型

    private string _type = "采集";

    /// <summary>步骤类型。</summary>
    public string Type
    {
        get => _type;
        set => SetField(ref _type, value);
    }

    #endregion

    #region 执行内容

    private string _content = string.Empty;

    /// <summary>执行内容描述。</summary>
    public string Content
    {
        get => _content;
        set => SetField(ref _content, value);
    }

    #endregion

    #region 判断条件

    private string _condition = string.Empty;

    /// <summary>判断条件。</summary>
    public string Condition
    {
        get => _condition;
        set => SetField(ref _condition, value);
    }

    #endregion

    #region 参考值

    private double _referenceValue;

    /// <summary>参考测试值，执行时按它生成测试值文本。</summary>
    public double ReferenceValue
    {
        get => _referenceValue;
        set => SetField(ref _referenceValue, value);
    }

    #endregion

    #region 测试值

    private string _value = "—";

    /// <summary>测试值文本。</summary>
    public string Value
    {
        get => _value;
        set => SetField(ref _value, value);
    }

    #endregion

    #region 结果状态

    private string _status = "未执行";

    /// <summary>结果状态：未执行 / 执行中 / PASS / FAIL。</summary>
    public string Status
    {
        get => _status;
        set
        {
            if (SetField(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusBrush));
                OnPropertyChanged(nameof(ResultText));
            }
        }
    }

    #endregion

    #region 单位与结果文本

    private string _unit = "V";

    /// <summary>测试值单位（如 V）。</summary>
    public string Unit
    {
        get => _unit;
        set => SetField(ref _unit, value);
    }

    /// <summary>「测试结果」列显示文本：未执行时显示占位符。</summary>
    public string ResultText => Status == "未执行" ? "—" : Status;

    #endregion

    #region 耗时

    private double _elapsedMs;

    /// <summary>步骤耗时（毫秒）。</summary>
    public double ElapsedMs
    {
        get => _elapsedMs;
        set => SetField(ref _elapsedMs, value);
    }

    #endregion
}

/// <summary>工位测试演示界面的固定色画刷缓存。</summary>
internal static class StationBrushes
{
    /// <summary>十六进制颜色到冻结画刷的缓存。</summary>
    private static readonly Dictionary<string, SolidColorBrush> Cache = new();

    /// <summary>按十六进制取缓存的冻结画刷。</summary>
    internal static SolidColorBrush Get(string hex)
    {
        if (Cache.TryGetValue(hex, out var cached))
        {
            return cached;
        }

        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        Cache[hex] = brush;
        return brush;
    }
}
