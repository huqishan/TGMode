using System;
using System.Windows.Controls;
using Module.StationTest.Features.ViewModels;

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
}
