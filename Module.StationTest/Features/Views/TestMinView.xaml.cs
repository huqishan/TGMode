using Module.StationTest.Features.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Module.StationTest.Features.Views;

/// <summary>
/// 单工位精简概览控件：测试进度环、条码、工位状态、统计、方案与当前测试项目。
/// 数据由 <see cref="TestViewModel"/> 提供，宿主也可自行注入 DataContext。
/// </summary>
public partial class TestMinView : UserControl
{
    /// <summary>设计器或宿主自行注入 DataContext 的场景使用。</summary>
    public TestMinView()
    {
        InitializeComponent();
        Unloaded += (_, _) => (DataContext as IDisposable)?.Dispose();
    }

    /// <summary>DI 宿主使用：解析 <see cref="TestViewModel"/> 并设置为 DataContext。</summary>
    /// <param name="viewModel">工位精简概览 ViewModel。</param>
    public TestMinView(TestViewModel viewModel) : this()
    {
        DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
    }
    /// <summary>双击条码区：弹出条码输入框，确定后写回当前工位。</summary>
    private void BarcodeText_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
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
}
