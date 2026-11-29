using System.Windows.Controls;

namespace Module.StationTest.Features.Views;

/// <summary>
/// 详细工位界面：三栏工位面板（每工位独立方案、启停、Step 分块测试数据与运行日志）。
/// DataContext 与工位预览页共享 <see cref="StationPreviewViewModel"/>，选中工位由面板点击切换。
/// </summary>
public partial class StationDetailView : UserControl
{
    #region 构造函数

    /// <summary>构造函数，初始化界面元素。</summary>
    public StationDetailView()
    {
        InitializeComponent();
    }

    #endregion
}
