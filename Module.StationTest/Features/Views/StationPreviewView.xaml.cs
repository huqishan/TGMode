using System;
using System.Windows.Controls;
using Module.StationTest.Features.ViewModels;

namespace Module.StationTest.Features.Views;

/// <summary>
/// 工位预览（精简信息）界面：以 ItemsControl 平铺多个单工位精简概览，
/// 每个小界面由 <see cref="TestMinView"/> 直接呈现。
/// </summary>
public partial class StationPreviewView : UserControl
{
    /// <summary>设计器或宿主自行注入 DataContext 的场景使用。</summary>
    public StationPreviewView()
    {
        InitializeComponent();
    }

    /// <summary>DI 宿主使用：解析 <see cref="StationPreviewViewModel"/> 并设置为 DataContext。</summary>
    /// <param name="viewModel">工位预览界面 ViewModel。</param>
    public StationPreviewView(StationPreviewViewModel viewModel) : this()
    {
        DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
    }
}
