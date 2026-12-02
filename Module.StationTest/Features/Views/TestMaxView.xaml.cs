using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Module.StationTest.Features.ViewModels;

namespace Module.StationTest.Features.Views;

/// <summary>
/// 详细工位界面（大视图，与 TestMinView 对应）：三栏工位面板（每工位独立方案、启停、Step 分块测试数据与运行日志）。
/// DataContext 与工位预览页共享 <see cref="StationPreviewViewModel"/>，选中工位由面板点击切换。
/// </summary>
public partial class TestMaxView : UserControl
{
    #region 构造函数

    /// <summary>构造函数，初始化界面元素。</summary>
    public TestMaxView()
    {
        InitializeComponent();
    }

    #endregion

    #region 事件处理

    /// <summary>点击左侧工步标题时，联动右侧分块表格滚动到对应分组。</summary>
    private void StepTitleList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StepTitleList.SelectedIndex < 0)
        {
            return;
        }

        (StepDetailItems.ItemContainerGenerator.ContainerFromIndex(StepTitleList.SelectedIndex) as FrameworkElement)?.BringIntoView();
    }

    /// <summary>双击条码区：弹出条码输入框，确定后写回当前工位。</summary>
    private void BarcodeText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || (sender as FrameworkElement)?.DataContext is not TestViewModel station)
        {
            return;
        }
        station.Model.IsBarcodeCardVisible = true;
    }

    /// <summary>条码输入框回车：把输入写回当前工位条码并隐藏输入条码卡；Esc 直接隐藏不写回。</summary>
    private void BarcodeInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || textBox.DataContext is not TestViewModel station)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            station.Model.Barcode = textBox.Text.Trim();
            station.Model.IsBarcodeCardVisible = false;
            e.Handled = true;
            textBox.Text = null;
        }
        else if (e.Key == Key.Escape)
        {
            station.Model.IsBarcodeCardVisible = false;
            e.Handled = true;
            textBox.Text = null;
        }
        
    }

    #endregion
}
