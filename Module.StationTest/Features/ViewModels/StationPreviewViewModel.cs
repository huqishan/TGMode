using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using ControlLibrary;
using Module.StationTest.Features.ViewModels.PresentationModels;
using Shared.Infrastructure.Events;

namespace Module.StationTest.Features.ViewModels;

/// <summary>
/// 工位预览（精简信息）界面 ViewModel。
/// 集合中的每个 <see cref="TestViewModel"/> 直接作为 TestMinView 的 DataContext，
/// 因此本类不重复定义卡片字段，只负责组织工位集合与顶部汇总信息。
/// </summary>
public sealed class StationPreviewViewModel : ViewModelBase
{
    #region 常量

    /// <summary>预览工位可选测试方案，覆盖所有样例工位，保证卡片 ComboBox 能正确回显。</summary>
    private static readonly string[] SchemeOptions =
    [
        "E514 · BMS静态检测",
        "E520 · 绝缘耐压",
        "E530 · 气密检测",
        "E540 · EOL综合"
    ];

    #endregion

    #region 字段

    private string _summaryText = string.Empty;
    private TestViewModel? _selectedStation;
    private bool _isDetailView;

    #endregion

    #region 构造函数

    /// <summary>
    /// 构造并填充预览工位集合。
    /// </summary>
    /// <param name="eventAggregator">事件聚合器，用于创建单工位 ViewModel。</param>
    public StationPreviewViewModel(IEventAggregator eventAggregator)
    {
        if (eventAggregator is null)
        {
            throw new ArgumentNullException(nameof(eventAggregator));
        }

        Stations = new ObservableCollection<TestViewModel>();

        AddStation(eventAggregator, "装配检测工位", "666666", "READY", 12, 4, 0.00, 16, 0, "E514 · BMS静态检测", "—");
        AddStation(eventAggregator, "绝缘耐压工位", "E5200143", "RUNNING", 8, 0, 18.62, 16, 50, "E520 · 绝缘耐压", "第 9 项 · 绝缘电阻");
        AddStation(eventAggregator, "气密检测工位", "E5300088", "PASS", 16, 0, 42.10, 16, 100, "E530 · 气密检测", "本轮完成 · 共 16 项");
        AddStation(eventAggregator, "EOL 综合工位", "E5400217", "FAIL", 11, 1, 5.25, 12, 100, "E540 · EOL综合", "第 12 项 · 漏电流");
        AddStation(eventAggregator, "充电回路工位", "E5140091", "READY", 0, 0, 0.00, 0, 0, "E514 · BMS静态检测", "—");
        AddStation(eventAggregator, "BMS 标定工位", "E5140092", "PAUSED", 6, 0, 12.40, 16, 38, "E514 · BMS静态检测", "第 7 项 · 闭环_BoostIntToIU");

        RefreshSummary();
        SelectedStation = Stations.Count > 0 ? Stations[0] : null;
    }

    #endregion

    #region 属性

    /// <summary>预览工位集合，元素类型与 TestMinView 的绑定契约一致。</summary>
    public ObservableCollection<TestViewModel> Stations { get; }

    /// <summary>界面标题。</summary>
    public string Title => "工位预览 · 精简信息";

    /// <summary>界面说明。</summary>
    public string Description => "同屏查看多个工位的运行状态、测试数据与当前项目。";

    /// <summary>右上角汇总：工位总数 / 测试中 / 异常。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetField(ref _summaryText, value);
    }

    /// <summary>详细工位视图当前选中的工位，决定底部信息区展示哪个工位的步骤 / 日志 / 报警。</summary>
    public TestViewModel? SelectedStation
    {
        get => _selectedStation;
        set => SetField(ref _selectedStation, value);
    }

    /// <summary>是否处于「详细工位」视图；由头部视图切换按钮控制。</summary>
    public bool IsDetailView
    {
        get => _isDetailView;
        set
        {
            if (SetField(ref _isDetailView, value))
            {
                OnPropertyChanged(nameof(IsCompactView));
            }
        }
    }

    /// <summary>是否处于「精简信息」视图，与 <see cref="IsDetailView"/> 互补；可写回以支持切换按钮双向绑定。</summary>
    public bool IsCompactView
    {
        get => !_isDetailView;
        set => IsDetailView = !value;
    }

    #endregion

    #region 内部方法

    /// <summary>创建一个工位卡片数据上下文并加入集合。</summary>
    private void AddStation(
        IEventAggregator eventAggregator,
        string name,
        string barcode,
        string status,
        int okCount,
        int ngCount,
        double elapsed,
        int total,
        double progress,
        string scheme,
        string currentItem)
    {
        TestViewModel station = new(eventAggregator);
        TestPresentationModel model = station.Model;

        model.StationName = name;
        model.Barcode = barcode;
        model.Status = status;
        model.OkCount = okCount;
        model.NgCount = ngCount;
        model.ElapsedSeconds = elapsed;
        model.TotalCount = total;
        model.Progress = progress;
        model.SchemeOptions = SchemeOptions;
        model.Scheme = scheme;
        model.CurrentItem = currentItem;

        int completed = (int)Math.Round(progress / 100d * station.Steps.Count);
        int failIndex = status == "FAIL" ? Math.Max(0, completed - 1) : -1;
        station.SetSampleResults(completed, failIndex);

        model.PropertyChanged += OnStationModelPropertyChanged;
        Stations.Add(station);
    }

    /// <summary>工位状态变化时刷新顶部汇总。</summary>
    private void OnStationModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TestPresentationModel.Status))
        {
            RefreshSummary();
        }
    }

    /// <summary>按当前集合重新统计工位总数、运行中数量与异常数量。</summary>
    private void RefreshSummary()
    {
        int running = Stations.Count(station => station.Model.Status == "RUNNING");
        int abnormal = Stations.Count(station => station.Model.Status == "FAIL");
        SummaryText = $"共 {Stations.Count} 个工位 · 测试中 {running} · 异常 {abnormal}";
    }

    #endregion
}
