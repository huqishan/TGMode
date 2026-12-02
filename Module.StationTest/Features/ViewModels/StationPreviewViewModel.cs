using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using ControlLibrary;
using Module.StationTest.Features.Services;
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

    /// <summary>方案管理未配置任何方案时的演示兜底选项，保证卡片 ComboBox 与测试演示可用。</summary>
    private static readonly string[] FallbackSchemeOptions =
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

    /// <summary>方案管理配置的方案名称列表（空配置时回退演示选项）。</summary>
    private readonly IReadOnlyList<string> _schemeOptions;

    /// <summary>方案名到业务步骤分组的映射，用于工位卡片步骤联动。</summary>
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _schemeStepGroups;

    #endregion

    #region 构造函数

    /// <summary>
    /// 构造并按工位配置填充预览工位集合，方案选项来自方案管理配置。
    /// </summary>
    /// <param name="eventAggregator">事件聚合器，用于创建单工位 ViewModel。</param>
    /// <param name="stationProfileProvider">工位配置读取器，提供配置中启用的工位。</param>
    /// <param name="schemeCatalogProvider">方案目录读取器，提供方案管理配置的方案。</param>
    public StationPreviewViewModel(
        IEventAggregator eventAggregator,
        IStationProfileProvider stationProfileProvider,
        ISchemeCatalogProvider schemeCatalogProvider)
    {
        if (eventAggregator is null)
        {
            throw new ArgumentNullException(nameof(eventAggregator));
        }

        if (stationProfileProvider is null)
        {
            throw new ArgumentNullException(nameof(stationProfileProvider));
        }

        if (schemeCatalogProvider is null)
        {
            throw new ArgumentNullException(nameof(schemeCatalogProvider));
        }

        IReadOnlyList<SchemeInfo> schemes = schemeCatalogProvider.GetSchemes();
        _schemeOptions = schemes.Count > 0 ? schemes.Select(scheme => scheme.Name).ToArray() : FallbackSchemeOptions;
        _schemeStepGroups = schemes.ToDictionary(
            scheme => scheme.Name,
            scheme => (IReadOnlyList<string>)scheme.StepGroupNames.ToList());

        Stations = new ObservableCollection<TestViewModel>();

        foreach (StationProfileInfo profile in stationProfileProvider.GetEnabledStations())
        {
            AddStation(eventAggregator, profile);
        }

        RefreshSummary();
        SelectedStation = Stations.Count > 0 ? Stations[0] : null;
    }

    #endregion

    #region 属性

    /// <summary>预览工位集合，元素类型与 TestMinView 的绑定契约一致。</summary>
    public ObservableCollection<TestViewModel> Stations { get; }

    /// <summary>界面标题，视图名称跟随当前视图切换变化。</summary>
    public string Title => IsDetailView ? "工位预览 · 详细工位" : "工位预览 · 精简信息";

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
                OnPropertyChanged(nameof(Title));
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

    /// <summary>按工位配置创建一个工位卡片数据上下文并加入集合（初始就绪、统计归零）。</summary>
    private void AddStation(IEventAggregator eventAggregator, StationProfileInfo profile)
    {
        TestViewModel station = new(eventAggregator);
        station.ConfigureSchemes(_schemeOptions, _schemeStepGroups);
        TestPresentationModel model = station.Model;

        model.StationName = profile.StationName;
        model.StationCode = profile.StationCode;
        model.Status = "READY";
        model.Scheme = _schemeOptions.FirstOrDefault() ?? string.Empty;
        model.CurrentItem = "—";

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
