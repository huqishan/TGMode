using System.Collections.ObjectModel;
using System.Linq;
using ControlLibrary;

namespace Module.StationTest.Features.ViewModels.PresentationModels;

/// <summary>
/// 按 Step 分组的测试数据块：承载分组标题、该组累计测试时间（ms）与组内步骤。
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

    #endregion

    #region 分组测试时间

    /// <summary>该组累计测试时间文本，例如「测试时间（ms）：1330 ms」。</summary>
    public string TestTimeText => $"测试时间（ms）：{Steps.Sum(step => step.ElapsedMs):0} ms";

    /// <summary>通知界面重新读取分组测试时间（步骤耗时变化后调用）。</summary>
    public void RefreshTestTime() => OnPropertyChanged(nameof(TestTimeText));

    #endregion

    #region 组内步骤

    /// <summary>本组测试步骤集合。</summary>
    public ObservableCollection<StationTestStepModel> Steps { get; } = new();

    #endregion
}
