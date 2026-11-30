using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using ControlLibrary;

namespace Module.StationTest.Features.ViewModels.PresentationModels;

/// <summary>
/// 按 Step 分组的测试数据块：承载分组标题、该组累计测试时间（s）与组内步骤。
/// 组内步骤与 TestViewModel.Steps 共享同一实例，测试值 / 结果变更会实时反映到界面。
/// </summary>
public sealed class StationTestStepGroupModel : ViewModelBase
{
    #region 分组标题

    private string _title = string.Empty;

    /// <summary>分组标题，例如「Step: 01.上电检测」。</summary>
    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    private string _shortTitle = string.Empty;

    /// <summary>分组短名（不含 Step 序号），用于中间区左侧的工步标题列表。</summary>
    public string ShortTitle
    {
        get => _shortTitle;
        set => SetField(ref _shortTitle, value);
    }

    #endregion

    #region 分组测试时间

    /// <summary>该组累计测试时间文本，例如「测试时间（s）：1330 s」。</summary>
    public string TestTimeText => $"测试时间（s）：{Steps.Sum(step => step.ElapsedMs):0} s";

    /// <summary>通知界面重新读取分组测试时间（步骤耗时变化后调用）。</summary>
    public void RefreshTestTime() => OnPropertyChanged(nameof(TestTimeText));

    #endregion

    #region 左侧工步列表摘要

    /// <summary>该组累计耗时（秒），供左侧「时间」列显示。</summary>
    public string ElapsedText => $"{Steps.Sum(step => step.ElapsedMs):0} s";

    /// <summary>该组聚合结果：FAIL 优先，其次执行中 / 进行中 / PASS / 未执行。</summary>
    public string ResultText
    {
        get
        {
            if (Steps.Any(step => step.Status == "FAIL")) return "FAIL";
            if (Steps.Any(step => step.Status == "执行中")) return "执行中";
            int done = Steps.Count(step => step.Status is "PASS" or "FAIL");
            if (done == 0) return "—";
            return done == Steps.Count ? "PASS" : "进行中";
        }
    }

    /// <summary>聚合结果颜色：PASS 绿 / FAIL 红 / 执行中蓝 / 未执行灰。</summary>
    public Brush StatusBrush => ResultText switch
    {
        "PASS" => StationBrushes.Get("#3DDC84"),
        "FAIL" => StationBrushes.Get("#FF6B6B"),
        "执行中" or "进行中" => StationBrushes.Get("#38BDF8"),
        _ => StationBrushes.Get("#8A93A6")
    };

    /// <summary>步骤状态 / 耗时变化后，通知左侧工步列表刷新摘要。</summary>
    public void RefreshSummary()
    {
        OnPropertyChanged(nameof(ElapsedText));
        OnPropertyChanged(nameof(ResultText));
        OnPropertyChanged(nameof(StatusBrush));
    }

    #endregion

    #region 组内步骤

    /// <summary>本组测试步骤集合。</summary>
    public ObservableCollection<StationTestStepModel> Steps { get; } = new();

    #endregion
}
