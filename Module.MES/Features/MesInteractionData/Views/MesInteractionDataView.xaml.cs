using System.Windows.Controls;
using Module.MES.Features.MesInteractionData.ViewModels;

namespace Module.MES.Features.MesInteractionData.Views;

/// <summary>
/// MES 交互数据查询界面（数据管理 → MES交互数据）。
/// </summary>
public partial class MesInteractionDataView : UserControl
{
    /// <summary>构造函数，由 DI 注入查询 ViewModel。</summary>
    public MesInteractionDataView(MesInteractionDataViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
