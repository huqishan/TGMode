using Module.Business.Features.OperationEditing.ViewModels;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Module.Business.Features.OperationEditing.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Module.Business.Features.OperationEditing.Views;

/// <summary>
/// 操作编辑器主视图：负责方法表选择联动、返回参数行刷新与 Lua 模板/脚本事件，
/// 仅做界面状态同步，业务数据一律经由 OperationEditorViewModel 处理。
/// </summary>
public partial class OperationEditorView : UserControl
{
    #region 私有字段与当前 ViewModel

    /// <summary>程序自身正在刷新返回参数行标记，用于抑制 SelectionChanged 级联。</summary>
    private bool _isRefreshingReturnParameters;

    /// <summary>程序正在刷新 Lua 模板下拉标记，用于抑制 SelectionChanged 级联。</summary>
    private bool _isRefreshingLuaScriptTemplates;

    /// <summary>程序正在同步方法表选中行标记，用于抑制选中变化事件反向应用方法。</summary>
    private bool _isSynchronizingMethodSelection;

    /// <summary>当前已订阅属性通知的 ViewModel，卸载或切换时解除订阅。</summary>
    private INotifyPropertyChanged? _subscribedViewModel;

    /// <summary>以强类型方式获取当前数据上下文。</summary>
    private OperationEditorViewModel? ViewModel => DataContext as OperationEditorViewModel;

    #endregion

    #region 构造与生命周期

    /// <summary>构造函数：挂接加载、卸载与数据上下文切换事件。</summary>
    public OperationEditorView()
    {
        InitializeComponent();
        Loaded += OperationEditorView_Loaded;
        Unloaded += OperationEditorView_Unloaded;
        DataContextChanged += OperationEditorView_DataContextChanged;
    }

    /// <summary>
    /// 控件加载后订阅当前 ViewModel，并同步脚本模板、参数编辑状态和返回参数。
    /// </summary>
    private void OperationEditorView_Loaded(object sender, RoutedEventArgs e)
    {
        AttachViewModelSubscription();
        RefreshEditorState();
    }

    /// <summary>
    /// 控件离开视觉树时解除属性通知订阅，避免视图被旧 ViewModel 长期引用。
    /// </summary>
    private void OperationEditorView_Unloaded(object sender, RoutedEventArgs e)
    {
        DetachViewModelSubscription(_subscribedViewModel);
    }

    /// <summary>
    /// 数据上下文切换时解除旧订阅；控件已加载时再订阅并刷新新编辑状态。
    /// </summary>
    private void OperationEditorView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachViewModelSubscription(e.OldValue as INotifyPropertyChanged);
        if (!IsLoaded)
        {
            return;
        }

        AttachViewModelSubscription();
        RefreshEditorState();
    }

    /// <summary>
    /// 将所有依赖当前 ViewModel 的界面状态同步到最新值。
    /// </summary>
    private void RefreshEditorState()
    {
        RefreshLuaScriptTemplateOptions();
        SynchronizeSupportedMethodSelection();
        EnableParameterEditing();
        RefreshReturnParametersFromEditorState();
    }

    #endregion

    #region 方法与模板选择事件

    /// <summary>方法表选中行变化：应用选中方法到编辑状态（程序性刷新或初始化时忽略）。</summary>
    private void OperationMethodDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRefreshingReturnParameters ||
            _isSynchronizingMethodSelection ||
            ViewModel?.IsInitializingOperationDrawer == true ||
            OperationMethodDataGrid.SelectedItem is not StationOperationMethodItem methodItem)
        {
            return;
        }

        ApplyMethod(methodItem);
    }

    /// <summary>双击方法表行：应用双击方法到编辑状态。</summary>
    private void OperationMethodDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        StationOperationMethodItem? methodItem =
            FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject)?.Item as StationOperationMethodItem;
        if (methodItem is null)
        {
            return;
        }

        ApplyMethod(methodItem);
        e.Handled = true;
    }

    /// <summary>Lua 模板下拉选择变化：将模板内容应用到当前编辑步骤（程序性刷新时忽略）。</summary>
    private void LuaScriptTemplateComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRefreshingLuaScriptTemplates ||
            LuaScriptTemplateComboBox.SelectedItem is not string templateName)
        {
            return;
        }

        ViewModel?.ApplyLuaScriptTemplate(templateName);
    }

    /// <summary>重新加载 Lua 模板候选并清空当前选中，避免残留模板名误触发应用。</summary>
    private void RefreshLuaScriptTemplateOptions()
    {
        _isRefreshingLuaScriptTemplates = true;
        try
        {
            ViewModel?.RefreshLuaScriptTemplateOptions();
            LuaScriptTemplateComboBox.SelectedItem = null;
        }
        finally
        {
            _isRefreshingLuaScriptTemplates = false;
        }
    }

    /// <summary>输入参数单元格提交编辑：刷新编辑态并延后重建共享业务值候选。</summary>
    private void InvokeParameterDataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        EnableParameterEditing();

        // CellEditEnding 发生时编辑控件尚未将最新参数类型和参数值回写到实体，延后到本次提交完成后刷新共享业务值集合。
        Dispatcher.BeginInvoke(() => ViewModel?.RefreshWorkStepValueOptionsFromEditingOperation());
    }

    /// <summary>
    /// Lua 编辑器执行脚本前提交参数表，并生成 name=value 格式的执行前缀。
    /// </summary>
    private void LuaEditView_BeforeExecute(object? sender, EventArgs e)
    {
        if (ViewModel?.IsLuaOperationSelected != true)
        {
            return;
        }
        luaEditView.ExecutionPrefixScript = ViewModel.BuildLuaExecutionPrefixScript();
    }

    /// <summary>
    /// 在任一参数值下拉框展开前刷新共享业务值集合，确保当前弹框中刚输入且尚未保存的新业务值立即可选。
    /// </summary>
    private void ParameterValueComboBox_DropDownOpened(object sender, EventArgs e)
    {
        ViewModel?.RefreshWorkStepValueOptionsFromEditingOperation();
    }

    #endregion

    #region 方法应用

    /// <summary>
    /// 将方法表选中项转换成步骤操作，并应用到当前编辑状态。
    /// </summary>
    private void ApplyMethod(StationOperationMethodItem methodItem)
    {
        if (ViewModel is null)
        {
            return;
        }

        WorkStepOperation? operation = ViewModel.CreateOperationFromMethodItem(methodItem);
        if (operation is null)
        {
            return;
        }

        ApplyMethod(operation);
    }

    /// <summary>
    /// 将步骤操作中的对象、方法和参数完整同步到编辑器。
    /// </summary>
    private void ApplyMethod(WorkStepOperation operation)
    {
        if (ViewModel is null)
        {
            return;
        }

        ViewModel.EditingOperation.OperationObjectName = operation.OperationObjectName;
        if (ViewModel.IsSystemOperationSelected || ViewModel.IsLuaOperationSelected)
        {
            ViewModel.EditingOperation.PCommandName = string.Empty;
        }
        ViewModel.EditingOperation.PCommandName = operation.PCommandName;
        ViewModel.EditingOperation.Summary = operation.Summary;
        ViewModel.EditingOperation.ReturnValue = operation.ReturnValue;
        ViewModel.EditingOperation.IsEditParameter = true;
        if (ViewModel.IsBusinessOperationSelected)
        {
            // 业务模式的输入/返回参数由镜像联动按业务配置自动重建（PCommandName 变化时已触发），
            // 方法模板不含业务数据，跳过手动同步，避免把刚重建的镜像覆盖为空。
            return;
        }

        ViewModel.EditingOperation.Parameters.Clear();

        foreach (InputParameter parameter in operation.Parameters.OrderBy(parameter => parameter.Num))
        {
            ViewModel.EditingOperation.Parameters.Add(parameter.Clone());
        }

        ViewModel.SelectedEditingInvokeParameter = ViewModel.EditingOperation.Parameters.FirstOrDefault();
        RefreshReturnParameters(operation);
    }

    #endregion

    #region ViewModel 属性通知

    /// <summary>订阅当前 ViewModel 的属性通知，重复调用时先解除旧订阅。</summary>
    private void AttachViewModelSubscription()
    {
        if (ViewModel is not INotifyPropertyChanged propertyChanged || ReferenceEquals(_subscribedViewModel, propertyChanged))
        {
            return;
        }

        DetachViewModelSubscription(_subscribedViewModel);
        _subscribedViewModel = propertyChanged;
        _subscribedViewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    /// <summary>解除指定 ViewModel 的属性通知订阅。</summary>
    private void DetachViewModelSubscription(INotifyPropertyChanged? propertyChanged)
    {
        if (propertyChanged is null)
        {
            return;
        }

        propertyChanged.PropertyChanged -= ViewModel_PropertyChanged;
        if (ReferenceEquals(_subscribedViewModel, propertyChanged))
        {
            _subscribedViewModel = null;
        }
    }

    /// <summary>
    /// 响应编辑器状态变化：方法/对象/指令变化时同步方法表选中行并刷新返回参数行，
    /// 返回值集合名变化时仅刷新返回参数行。
    /// </summary>
    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(OperationEditorViewModel.EditingOperation)
            or nameof(OperationEditorViewModel.StationOperationMethodCollection)
            or nameof(WorkStepOperation.OperationObjectName)
            or nameof(WorkStepOperation.PCommandName))
        {
            SynchronizeSupportedMethodSelection();
        }

        if (e.PropertyName is nameof(WorkStepOperation.OperationObjectName)
            or nameof(WorkStepOperation.PCommandName)
            or nameof(WorkStepOperation.ReturnValue))
        {
            RefreshReturnParametersFromEditorState();
        }
    }

    #endregion

    #region 编辑状态同步

    /// <summary>
    /// 根据当前步骤保存的操作对象和方法名称恢复“支持的方法/指令”选中行。
    /// 此处仅同步 DataGrid 的视觉状态，不重新应用方法，避免编辑步骤时覆盖已经保存的输入参数和返回参数。
    /// </summary>
    private void SynchronizeSupportedMethodSelection()
    {
        if (ViewModel is null)
        {
            return;
        }

        StationOperationMethodItem? selectedMethod = ViewModel.StationOperationMethodCollection.FirstOrDefault(item =>
            string.Equals(item.OperationObject, ViewModel.EditingOperation.OperationObjectName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.InvokeMethod, ViewModel.EditingOperation.PCommandName, StringComparison.OrdinalIgnoreCase));

        _isSynchronizingMethodSelection = true;
        try
        {
            OperationMethodDataGrid.SelectedItem = selectedMethod;
            if (selectedMethod is not null)
            {
                OperationMethodDataGrid.ScrollIntoView(selectedMethod);
            }
        }
        finally
        {
            _isSynchronizingMethodSelection = false;
        }
    }

    /// <summary>恢复非 Lua 步骤的参数编辑标记。</summary>
    private void EnableParameterEditing()
    {
        if (ViewModel is null || ViewModel.IsLuaOperationSelected)
        {
            return;
        }

        ViewModel.EditingOperation.IsEditParameter = true;
    }

    /// <summary>
    /// 按当前编辑状态刷新返回参数行：Lua 步骤清空行（键在保存时从脚本提取），
    /// 其它步骤以已保存行为快照整体替换。
    /// </summary>
    private void RefreshReturnParametersFromEditorState()
    {
        if (ViewModel is null)
        {
            return;
        }

        if (ViewModel.IsLuaOperationSelected)
        {
            _isRefreshingReturnParameters = true;
            try
            {
                ViewModel.ClearStepEditorReturnParameterRows();
            }
            finally
            {
                _isRefreshingReturnParameters = false;
            }

            return;
        }

        WorkStepOperation editingOperation = new()
        {
            OperationObjectName = ViewModel.EditingOperation.OperationObjectName,
            PCommandName = ViewModel.EditingOperation.PCommandName,
            ReturnValues = new ObservableCollection<ReturnValue>(
                ViewModel.EditingOperation.ReturnValues
                    .OrderBy(returnValue => returnValue.Num)
                    .Select(returnValue => returnValue.Clone()))
        };
        RefreshReturnParameters(editingOperation);
    }

    /// <summary>以抑制级联的方式用指定步骤的返回值行整体替换编辑器返回参数行。</summary>
    private void RefreshReturnParameters(WorkStepOperation? operation)
    {
        if (ViewModel is null)
        {
            return;
        }

        _isRefreshingReturnParameters = true;
        try
        {
            ViewModel.ReplaceStepEditorReturnParameterRows(operation);
        }
        finally
        {
            _isRefreshingReturnParameters = false;
        }
    }

    #endregion

    #region 视觉树辅助

    /// <summary>
    /// 从事件源向上查找指定类型的视觉树父级。
    /// </summary>
    private static T? FindAncestor<T>(DependencyObject? source)
        where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T target)
            {
                return target;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    #endregion
}
