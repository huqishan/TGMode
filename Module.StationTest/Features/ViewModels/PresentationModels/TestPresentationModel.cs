using System;
using System.Collections.Generic;
using System.Windows.Media;
using ControlLibrary;

namespace Module.StationTest.Features.ViewModels.PresentationModels;

/// <summary>
/// 单工位精简概览的绑定模型：承载工位名称、进度、条码、状态、统计与方案等界面属性。
/// 状态与进度的派生显示属性（徽章配色、进度环弧偏移）随主属性联动刷新。
/// </summary>
public sealed class TestPresentationModel : ViewModelBase
{
    #region 常量

    /// <summary>与 TestMinView 环几何一致的弧长（以描边厚度为单位）：(124 - 10) * π / 10。</summary>
    private const double ArcDashLength = 35.814;

    /// <summary>状态徽章底色。</summary>
    public Brush StatusBackground => Status switch
    {
        "PASS" => GetBrush("#123A2A"),
        "FAIL" => GetBrush("#3A1D24"),
        "RUNNING" => GetBrush("#12304A"),
        "PAUSED" => GetBrush("#3A2F12"),
        "STOPPED" => GetBrush("#2A2A38"),
        _ => GetBrush("#223044")
    };

    /// <summary>状态徽章文字颜色。</summary>
    public Brush StatusForeground => Status switch
    {
        "PASS" => GetBrush("#3DDC84"),
        "FAIL" => GetBrush("#FF6B6B"),
        "RUNNING" => GetBrush("#38BDF8"),
        "PAUSED" => GetBrush("#F5C451"),
        "STOPPED" => GetBrush("#C7CEDB"),
        _ => GetBrush("#A9BAD0")
    };

    /// <summary>进度环颜色，跟随状态。</summary>
    public Brush ProgressBrush => Status switch
    {
        "PASS" => GetBrush("#18A058"),
        "FAIL" => GetBrush("#E5484D"),
        "PAUSED" => GetBrush("#F5B041"),
        "STOPPED" => GetBrush("#8A93A6"),
        _ => GetBrush("#2F6BFF")
    };

    #endregion

    #region Properties

    #region 工位名称

    private string _stationName = "装配检测工位";

    /// <summary>工位名称。</summary>
    public string StationName
    {
        get => _stationName;
        set => SetField(ref _stationName, value);
    }

    #endregion

    #region 工位编码

    private string _stationCode = "ST-01";

    /// <summary>工位编码。</summary>
    public string StationCode
    {
        get => _stationCode;
        set => SetField(ref _stationCode, value);
    }

    #endregion

    #region 测试进度

    private double _progress = 100d;

    /// <summary>测试进度（0-100），驱动进度环弧长与中心百分比。</summary>
    public double Progress
    {
        get => _progress;
        set
        {
            if (SetField(ref _progress, Math.Clamp(value, 0d, 100d)))
            {
                OnPropertyChanged(nameof(ProgressArcOffset));
            }
        }
    }

    /// <summary>进度环弧偏移量，按进度换算。</summary>
    public double ProgressArcOffset => ArcDashLength * (1d - Progress / 100d);

    #endregion

    #region 当前条码

    private string _barcode = "666666";

    /// <summary>当前条码，允许直接输入或扫码，回车启动。</summary>
    public string Barcode
    {
        get => _barcode;
        set => SetField(ref _barcode, value, trimString: true);
    }

    #endregion

    #region 条码卡显示状态

    private bool _isBarcodeCardVisible = false;

    /// <summary>条码输入卡（TestMaxView 页面中间的 productid 输入区）是否显示；回车确认后置为隐藏。</summary>
    public bool IsBarcodeCardVisible
    {
        get => _isBarcodeCardVisible;
        set => SetField(ref _isBarcodeCardVisible, value);
    }

    #endregion

    #region 工位测试状态

    private string _status = "FAIL";

    /// <summary>工位测试状态：READY / RUNNING / PAUSED / PASS / FAIL / STOPPED。</summary>
    public string Status
    {
        get => _status;
        set
        {
            if (SetField(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusBackground));
                OnPropertyChanged(nameof(StatusForeground));
                OnPropertyChanged(nameof(ProgressBrush));
            }
        }
    }

    #endregion

    #region 测试OK数

    private int _okCount = 12;

    /// <summary>测试OK数。</summary>
    public int OkCount
    {
        get => _okCount;
        set => SetField(ref _okCount, value);
    }

    #endregion

    #region 测试NG数

    private int _ngCount = 9;

    /// <summary>测试NG数。</summary>
    public int NgCount
    {
        get => _ngCount;
        set => SetField(ref _ngCount, value);
    }

    #endregion

    #region 本轮耗时

    private double _elapsedSeconds = 5.26;

    /// <summary>本轮累计耗时（秒）。</summary>
    public double ElapsedSeconds
    {
        get => _elapsedSeconds;
        set => SetField(ref _elapsedSeconds, value);
    }

    #endregion

    #region 测试总数

    private int _totalCount = 21;

    /// <summary>测试总数。</summary>
    public int TotalCount
    {
        get => _totalCount;
        set => SetField(ref _totalCount, value);
    }

    #endregion

    #region 当前测试方案

    private string _scheme = "E514 · BMS静态检测";

    /// <summary>当前测试方案。</summary>
    public string Scheme
    {
        get => _scheme;
        set => SetField(ref _scheme, value);
    }

    #endregion

    #region 当前测试项目

    private string _currentItem = "本轮完成 · 共 16 项";

    /// <summary>当前测试项目描述。</summary>
    public string CurrentItem
    {
        get => _currentItem;
        set => SetField(ref _currentItem, value);
    }

    #endregion

    #endregion

    /// <summary>可选测试方案集合。</summary>
    public IEnumerable<string> SchemeOptions { get; set; } =
        new[] { "E514 · BMS静态检测", "E520 · 绝缘耐压" };

    #region 画刷缓存

    private static readonly Dictionary<string, SolidColorBrush> BrushCache = new();

    /// <summary>按十六进制取缓存的冻结画刷。</summary>
    private static SolidColorBrush GetBrush(string hex)
    {
        if (BrushCache.TryGetValue(hex, out var cached))
        {
            return cached;
        }

        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        BrushCache[hex] = brush;
        return brush;
    }

    #endregion
}
