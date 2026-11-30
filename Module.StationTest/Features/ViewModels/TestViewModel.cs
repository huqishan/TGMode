using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using ControlLibrary;
using Module.StationTest.Features.ViewModels.PresentationModels;
using Shared.Infrastructure.Events;

namespace Module.StationTest.Features.ViewModels;

/// <summary>
/// 单工位精简概览 ViewModel：持有启停命令与演示执行流程（计时推进进度、按轮次判定并累加统计），
/// 界面绑定属性集中在 <see cref="TestPresentationModel"/>。
/// 后续接入真实执行服务时，可将 Start/Pause/Stop 内部逻辑替换为对执行服务的调用。
/// </summary>
public sealed class TestViewModel : ViewModelBase, IDisposable
{
    #region 常量

    /// <summary>一轮演示测试的总时长（秒）。</summary>
    private const double TotalSecondsPerRun = 5.3;

    /// <summary>演示一轮判定为 PASS 的概率。</summary>
    private const double PassProbability = 0.85;

    /// <summary>单个测试步骤的演示耗时（秒），16 步合计约 5.3 秒。</summary>
    private const double StepDurationS = 3;

    /// <summary>演示用默认测试步骤：名称、分组、参考值与判断条件。</summary>
    private static readonly (string Name, string Group, double Value, string Condition)[] DefaultSteps =
    [
        ("仅上电_总线负载端电压", "上电检测", 4.3068, "<= 50"),
        ("仅上电_直流充电唤醒电压", "上电检测", 0.36812, "<= 50"),
        ("仅上电_BoostIntToIU", "上电检测", -0.063388, "<= 50"),
        ("闭环_总线负载端电压", "上电检测", 375.87, "== 342 ± 5"),
        ("闭环_直流充电唤醒电压", "上电检测", 0.091844, "<= 50"),
        ("新预充_总线负载端电压", "充电回路", 12.0619, "<= 50"),
        ("新预充_BoostIntToIU", "充电回路", 0, "<= 50"),
        ("预主正_总线负载端电压", "充电回路", 375.87, "== 342 ± 5"),
        ("预主正_直流充电唤醒电压", "充电回路", 0.42485, "<= 50"),
        ("闭环_直流充电唤醒电压", "充电回路", 375.87, "== 342 ± 5"),
        ("闭环_BoostIntToIU", "充电回路", 373, "> 342"),
        ("新直充_直流充电唤醒电压", "充电回路", 2.3043, "<= 50"),
        ("新直充_BoostIntToIU", "充电回路", 373, "<= 50"),
        ("新主正_总线负载端电压", "主正回路", 5.318, "<= 50"),
        ("新主正_直流充电唤醒电压", "主正回路", 0.025352, "<= 50"),
        ("新直充_总线负载端电压", "主正回路", 0.0821, "<= 50"),
    ];

    #endregion

    #region 字段

    /// <summary>事件聚合器，供后续发布测试进度 / 状态事件使用。</summary>
    private readonly IEventAggregator _eventAggregator;

    /// <summary>演示执行计时器，运行期间推进耗时与进度。</summary>
    private readonly DispatcherTimer _timer;

    /// <summary>演示用随机数发生器。</summary>
    private readonly Random _random = new();

    /// <summary>界面绑定模型，承载全部展示属性。</summary>
    private readonly TestPresentationModel _model;

    /// <summary>开始命令。</summary>
    private readonly RelayCommand _startCommand;

    /// <summary>暂停 / 继续命令。</summary>
    private readonly RelayCommand _pauseCommand;

    /// <summary>停止命令。</summary>
    private readonly RelayCommand _stopCommand;

    /// <summary>删除当前测试项目命令（仅运行中可用）。</summary>
    private readonly RelayCommand _removeCurrentItemCommand;

    /// <summary>每工位独立的测试步骤集合，驱动面板数据表与底部步骤信息表。</summary>
    private readonly ObservableCollection<StationTestStepModel> _steps = new();

    /// <summary>每工位独立的运行日志。</summary>
    private readonly ObservableCollection<string> _logs = new();

    /// <summary>每工位独立的报警信息。</summary>
    private readonly ObservableCollection<string> _alarms = new();

    /// <summary>按 Step 分组的测试数据块，与 _steps 共享步骤实例。</summary>
    private readonly ObservableCollection<StationTestStepGroupModel> _stepGroups = new();

    /// <summary>当前执行到的步骤下标。</summary>
    private int _currentStepIndex;

    /// <summary>当前步骤已累计的演示耗时（秒）。</summary>
    private double _stepElapsedS;

    /// <summary>本轮预定判定失败时的失败步骤下标，开始测试时决定。</summary>
    private int _failStepIndex = -1;

    /// <summary>本轮预定判定结果，开始测试时决定。</summary>
    private bool _runWillPass;

    /// <summary>是否已释放，保证 Dispose 幂等。</summary>
    private bool _disposed;

    #endregion

    #region 构造函数

    /// <summary>
    /// 构造函数，初始化绑定模型、命令与演示计时器。
    /// </summary>
    /// <param name="eventAggregator">事件聚合器。</param>
    public TestViewModel(IEventAggregator eventAggregator)
    {
        _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));

        _model = new TestPresentationModel();
        _model.PropertyChanged += OnModelPropertyChanged;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => OnTimerTick();

        _startCommand = new RelayCommand(_ => Start(), _ => _model.Status is not ("RUNNING" or "PAUSED"));
        _pauseCommand = new RelayCommand(_ => TogglePause(), _ => _model.Status is "RUNNING" or "PAUSED");
        _stopCommand = new RelayCommand(_ => Stop(), _ => _model.Status is "RUNNING" or "PAUSED");
        _removeCurrentItemCommand = new RelayCommand(_ => RemoveCurrentItem(), _ => _model.Status == "RUNNING");

        ResetSteps();
    }

    #endregion

    #region 属性与命令

    /// <summary>事件聚合器，供后续发布测试事件使用。</summary>
    public IEventAggregator EventAggregator => _eventAggregator;

    /// <summary>界面绑定模型，承载工位名称、进度、条码、状态、统计与方案等展示属性。</summary>
    public TestPresentationModel Model => _model;

    /// <summary>开始测试命令。</summary>
    public ICommand StartCommand => _startCommand;

    /// <summary>暂停 / 继续命令。</summary>
    public ICommand PauseCommand => _pauseCommand;

    /// <summary>停止命令。</summary>
    public ICommand StopCommand => _stopCommand;

    /// <summary>删除当前测试项目命令，仅测试运行中可用。</summary>
    public ICommand RemoveCurrentItemCommand => _removeCurrentItemCommand;

    /// <summary>每工位独立的测试步骤集合。</summary>
    public ObservableCollection<StationTestStepModel> Steps => _steps;

    /// <summary>每工位独立的运行日志。</summary>
    public ObservableCollection<string> Logs => _logs;

    /// <summary>每工位独立的报警信息。</summary>
    public ObservableCollection<string> Alarms => _alarms;

    /// <summary>按 Step 分组的测试数据块，驱动工位面板的分块数据表。</summary>
    public ObservableCollection<StationTestStepGroupModel> StepGroups => _stepGroups;

    /// <summary>进度条右侧文字，例如「100% 16/16」。</summary>
    public string ProgressText => $"{_model.Progress:0}% {_steps.Count(step => step.Status is "PASS" or "FAIL")}/{_steps.Count}";

    #endregion

    #region 公开方法

    /// <summary>
    /// 停止演示计时器并解除模型事件订阅，界面卸载或宿主释放时调用。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _timer.Stop();
        _model.PropertyChanged -= OnModelPropertyChanged;
        _disposed = true;
    }

    /// <summary>为静态样例工位预填已完成项（只改步骤数据，不写日志、不改变步骤数量）。</summary>
    /// <param name="completed">已完成项数量。</param>
    /// <param name="failIndex">指定为 FAIL 的步骤下标；-1 表示全部 PASS。</param>
    public void SetSampleResults(int completed, int failIndex = -1)
    {
        int count = Math.Clamp(completed, 0, _steps.Count);
        for (int i = 0; i < count; i++)
        {
            StationTestStepModel step = _steps[i];
            bool pass = i != failIndex;
            step.Value = pass
                ? step.ReferenceValue.ToString("0.######")
                : (step.ReferenceValue * 1.2).ToString("0.######");
            step.Status = pass ? "PASS" : "FAIL";
            step.ElapsedMs = 230 + (i % 7) * 18 * 1000;
        }

        RefreshProgressState();
    }

    #endregion

    #region 内部方法

    /// <summary>模型状态变化时刷新命令可用性。</summary>
    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TestPresentationModel.Status))
        {
            _startCommand.RaiseCanExecuteChanged();
            _pauseCommand.RaiseCanExecuteChanged();
            _stopCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>开始一轮测试：重置进度、步骤与耗时，状态置为运行中。</summary>
    private void Start()
    {
        if (_model.Status is "RUNNING" or "PAUSED")
        {
            return;
        }

        ResetSteps();
        _model.ElapsedSeconds = 0;
        _runWillPass = _random.NextDouble() < PassProbability;
        _failStepIndex = _runWillPass ? -1 : _random.Next(_steps.Count);
        _currentStepIndex = 0;
        _stepElapsedS = 0;
        _model.Status = "RUNNING";
        _model.CurrentItem = $"第 1 项 · {_steps[0].Name}";
        _model.Progress = 0;
        AddLog($"开始测试：方案 {_model.Scheme}，条码 {_model.Barcode}。");
        _timer.Start();
    }

    /// <summary>暂停 / 继续本轮测试。</summary>
    private void TogglePause()
    {
        switch (_model.Status)
        {
            case "RUNNING":
                _model.Status = "PAUSED";
                _timer.Stop();
                _model.CurrentItem = "执行已挂起，点击「继续」恢复";
                break;
            case "PAUSED":
                _model.Status = "RUNNING";
                _model.CurrentItem = "测试执行中…";
                _timer.Start();
                break;
        }
    }

    /// <summary>手动停止本轮测试，结果作废且不计入统计。</summary>
    private void Stop()
    {
        if (_model.Status is not ("RUNNING" or "PAUSED"))
        {
            return;
        }

        _timer.Stop();
        _model.Status = "STOPPED";
        _model.CurrentItem = "本轮测试已停止，结果作废";
    }

    /// <summary>计时回调：累计耗时并按步骤推进演示执行。</summary>
    private void OnTimerTick()
    {
        _model.ElapsedSeconds += _timer.Interval.TotalSeconds;
        AdvanceSteps(_timer.Interval.TotalSeconds);
    }

    /// <summary>按步骤推进演示执行：当前步骤计时，达到单步耗时后判定并切换到下一步。</summary>
    private void AdvanceSteps(double deltaS)
    {
        if (_steps.Count == 0 || _currentStepIndex >= _steps.Count)
        {
            _timer.Stop();
            FinishRun();
            return;
        }

        _stepElapsedS += deltaS;
        StationTestStepModel step = _steps[_currentStepIndex];
        step.Status = "执行中";
        step.ElapsedMs = _stepElapsedS;
        _model.Progress = Math.Round(_currentStepIndex * 100d / _steps.Count);
        RefreshProgressState();
        _model.CurrentItem = $"第 {step.Index} 项 · {step.Name}";

        if (_stepElapsedS < StepDurationS)
        {
            return;
        }

        CompleteStep(step);
        _currentStepIndex++;
        _stepElapsedS = 0;

        if (_currentStepIndex >= _steps.Count)
        {
            _timer.Stop();
            FinishRun();
        }
    }

    /// <summary>完成单个步骤：写测试值与判定结果，失败步骤追加报警。</summary>
    private void CompleteStep(StationTestStepModel step)
    {
        bool pass = _currentStepIndex != _failStepIndex;
        step.Value = pass ? step.ReferenceValue.ToString("0.######") : (step.ReferenceValue * 1.2).ToString("0.######");
        step.Status = pass ? "PASS" : "FAIL";
        step.ElapsedMs = StepDurationS;
        AddLog($"第 {step.Index} 项 {step.Name} 判定 {step.Status}，耗时 {StepDurationS:0} s。");

        if (!pass)
        {
            AddAlarm($"第 {step.Index} 项 {step.Name} 判定 FAIL（条件 {step.Condition}）。");
        }

        RefreshProgressState();
    }

    /// <summary>本轮结束：按预定结果更新状态并累加统计。</summary>
    private void FinishRun()
    {
        if (_runWillPass)
        {
            _model.Status = "PASS";
            _model.OkCount++;
        }
        else
        {
            _model.Status = "FAIL";
            _model.NgCount++;
        }

        _model.TotalCount++;
        _model.Progress = 100;
        _model.CurrentItem = $"本轮完成 · 共 {_steps.Count} 项";
        AddLog($"本轮测试结束：{_model.Status}，共 {_steps.Count} 项。");
        RefreshProgressState();
    }

    /// <summary>按默认演示数据生成或重置每工位独立的步骤集合。</summary>
    private void ResetSteps()
    {
        _steps.Clear();
        for (int i = 0; i < DefaultSteps.Length; i++)
        {
            (string name, string group, double value, string condition) = DefaultSteps[i];
            _steps.Add(new StationTestStepModel
            {
                Index = i + 1,
                Name = name,
                Group = group,
                Type = "采集",
                Content = $"采集 {name} + 校验 {condition}",
                Condition = condition,
                ReferenceValue = value,
                Value = "—",
                Status = "未执行",
                ElapsedMs = 0
            });
        }

        RebuildGroups();
        RefreshProgressState();
    }

    /// <summary>删除当前执行中的测试项目，并保持剩余步骤序号连续。</summary>
    private void RemoveCurrentItem()
    {
        if (_steps.Count == 0)
        {
            return;
        }

        int index = Math.Clamp(_currentStepIndex, 0, _steps.Count - 1);
        StationTestStepModel removed = _steps[index];
        _steps.RemoveAt(index);
        for (int i = index; i < _steps.Count; i++)
        {
            _steps[i].Index = i + 1;
        }

        AddLog($"删除当前测试项目：{removed.Name}。");
        RebuildGroups();
        RefreshProgressState();

        if (_steps.Count == 0)
        {
            _timer.Stop();
            FinishRun();
            return;
        }

        if (_currentStepIndex >= _steps.Count)
        {
            _currentStepIndex = _steps.Count - 1;
        }

        _stepElapsedS = 0;
        _model.CurrentItem = $"第 {_steps[_currentStepIndex].Index} 项 · {_steps[_currentStepIndex].Name}";
    }

    /// <summary>按步骤 Group 重建 Step 分块，GroupBy 保持首次出现顺序。</summary>
    private void RebuildGroups()
    {
        _stepGroups.Clear();
        int index = 0;
        foreach (IGrouping<string, StationTestStepModel> group in _steps.GroupBy(step => step.Group))
        {
            index++;
            StationTestStepGroupModel model = new() { Title = $"Step: {index:00}.{group.Key}", ShortTitle = group.Key };
            foreach (StationTestStepModel step in group)
            {
                model.Steps.Add(step);
            }

            _stepGroups.Add(model);
        }
    }

    /// <summary>刷新各分组测试时间（ms）与进度文字。</summary>
    private void RefreshProgressState()
    {
        foreach (StationTestStepGroupModel group in _stepGroups)
        {
            group.RefreshTestTime();
            group.RefreshSummary();
        }

        OnPropertyChanged(nameof(ProgressText));
    }

    /// <summary>写入一条带时间戳的运行日志（最新在前）。</summary>
    private void AddLog(string message)
    {
        _logs.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
    }

    /// <summary>写入一条带时间戳的报警信息（最新在前）。</summary>
    private void AddAlarm(string message)
    {
        _alarms.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
    }

    #endregion
}
