using ControlLibrary;
using ControlLibrary.Controls.Loading;
using Module.Business.Features.LuaScriptConfiguration.Models;
using Module.Business.Features.SchemeConfiguration.Models;
using Module.Business.Features.StationConfiguration.Models;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Module.Business.Features.SchemeConfiguration.ViewModels.PresentationModels;
using Module.Business.Features.BusinessConfiguration.Services;
using Module.Business.Features.BusinessConfiguration.ViewModels.PresentationModels;
using Module.Business.Features.LuaScriptConfiguration.Services;
using Module.Business.Features.SchemeConfiguration.Services;
using Module.Business.Features.StationConfiguration.Services;
using Module.Business.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Module.Business.Features.SchemeConfiguration.ViewModels;
public sealed class SchemeConfigurationViewModel : ViewModelProperties
{
    #region 状态颜色

    private static readonly Brush SuccessBrush =
        new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));

    private static readonly Brush WarningBrush =
        new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EA580C"));

    private static readonly Brush NeutralBrush =
        new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));

    #endregion

    #region 私有字段

    private SchemeConfigurationCatalog _catalog = SchemeConfigurationStore.LoadCatalog();
    private DateTime _lastCreateOrCopyCommandAt = DateTime.MinValue;
    private bool _isBusinessStepParameterDrawerOpen;
    private bool _isBatchBusinessStepDrawerOpen;
    private string _batchBusinessStepSearchText = string.Empty;
    private SchemeBusinessStepItem? _editingSchemeBusinessStep;
    private SchemeBusinessStepItem? _originalSchemeBusinessStep;
    private bool _isNewSchemeBusinessStep;
    private readonly ObservableCollection<BusinessProfile> _businessProfiles = BusinessConfigurationStore.Load();

    #endregion

    /// <summary>
    /// 独立的方案判断条件编辑器，由方案页面组合并通过右侧抽屉展示。
    /// </summary>
    public SchemeConditionEditorViewModel ConditionEditor { get; }

    #region 集合属性

    public ObservableCollection<SchemeProfile> Schemes => _catalog.Schemes;

    /// <summary>
    /// 业务配置中已有的业务名称集合，供方案业务类型下拉选择。
    /// </summary>
    public ObservableCollection<string> BusinessNameOptions { get; } = new(
        BusinessConfigurationStore.Load()
            .Select(businessProfile => businessProfile.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name));

    /// <summary>当前内置业务中类型为“业务值”的输入参数。</summary>
    public ObservableCollection<SchemeBusinessStepParameterItem> BusinessStepInputParameters { get; } = new();

    /// <summary>当前内置业务中勾选显示到界面的返回参数。</summary>
    public ObservableCollection<SchemeBusinessStepParameterItem> BusinessStepReturnParameters { get; } = new();

    /// <summary>返回参数判断符号固定集合。</summary>
    public ObservableCollection<string> JudgeOperators { get; } = new()
    {
        "NA",
        "=",
        "≠",
        ">",
        "≥",
        "<",
        "≤",
        "＜{0}＜",
        "≤{0}≤",
        "()",
        "!()",
        "黑名单",
        "白名单",
    };
    /// <summary>
    /// 根据内置业务名称刷新抽屉中的输入参数和返回参数展示。
    /// </summary>
    public void SelectBusinessProfile(string businessName)
    {
        BusinessStepInputParameters.Clear();
        BusinessStepReturnParameters.Clear();
        BusinessProfile? businessProfile = _businessProfiles.FirstOrDefault(item =>
            string.Equals(item.Name, businessName, StringComparison.OrdinalIgnoreCase));
        if (businessProfile is null)
        {
            return;
        }

        foreach (InputParameter parameter in businessProfile.Operations
                     .SelectMany(operation => operation.Parameters)
                     .Where(parameter => string.Equals(parameter.ParameterType?.Trim(), "业务值", StringComparison.Ordinal))
                     // 同一内置业务的多个步骤可能引用同名业务值，界面只保留首次出现项。
                     .DistinctBy(
                         parameter => parameter.Value?.Trim() ?? string.Empty,
                         StringComparer.OrdinalIgnoreCase))
        {
            BusinessStepInputParameters.Add(new SchemeBusinessStepParameterItem
            {
                Name = parameter.Value,
                Value = parameter.ParameterName
            });
        }

        foreach ((WorkStepOperation operation, ReturnValue returnValue) in businessProfile.Operations
                     .SelectMany(operation => operation.ReturnValues
                         .Where(returnValue => returnValue.IsShowView)
                         .Select(returnValue => (operation, returnValue)))
                     // 多个步骤可能配置出相同的完整返回值名称，页面和方案实例只保留首次出现项。
                     .DistinctBy(
                         item => string.IsNullOrWhiteSpace(item.operation.ReturnValue)
                             ? item.returnValue.ReturnParameterName?.Trim() ?? string.Empty
                             : $"{item.operation.ReturnValue.Trim()}_{item.returnValue.ReturnParameterName?.Trim()}",
                         StringComparer.OrdinalIgnoreCase))
        {
            string returnValueName = string.IsNullOrWhiteSpace(operation.ReturnValue)
                ? returnValue.ReturnParameterName
                : $"{operation.ReturnValue}_{returnValue.ReturnParameterName}";
            BusinessStepReturnParameters.Add(new SchemeBusinessStepParameterItem
            {
                Name = returnValueName,
                Value = returnValueName,
                Unit = returnValue.Unit
            });
        }
    }

    /// <summary>
    /// 切换内置业务并合并参数；新业务中不存在的旧参数继续保留，但标记为不使用。
    /// </summary>
    public void SwitchBusinessProfile(string businessName)
    {
        List<SchemeBusinessStepParameterItem> previousInputParameters = BusinessStepInputParameters
            .Select(parameter => parameter.Clone())
            .ToList();
        List<SchemeBusinessStepParameterItem> previousReturnParameters = BusinessStepReturnParameters
            .Select(parameter => parameter.Clone())
            .ToList();

        SelectBusinessProfile(businessName);

        HashSet<string> currentInputNames = new(
            BusinessStepInputParameters.Select(parameter => parameter.Name?.Trim() ?? string.Empty),
            StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < BusinessStepInputParameters.Count; index++)
        {
            string parameterName = BusinessStepInputParameters[index].Name?.Trim() ?? string.Empty;
            SchemeBusinessStepParameterItem? previousParameter = previousInputParameters.FirstOrDefault(parameter =>
                string.Equals(parameter.Name?.Trim(), parameterName, StringComparison.OrdinalIgnoreCase));
            if (previousParameter is not null)
            {
                previousParameter.IsUsed = true;
                BusinessStepInputParameters[index] = previousParameter;
            }
        }

        foreach (SchemeBusinessStepParameterItem legacyParameter in previousInputParameters.Where(parameter =>
                     !currentInputNames.Contains(parameter.Name?.Trim() ?? string.Empty)))
        {
            legacyParameter.IsUsed = false;
            BusinessStepInputParameters.Add(legacyParameter);
        }

        HashSet<string> currentReturnNames = new(
            BusinessStepReturnParameters.Select(parameter => parameter.Value?.Trim() ?? string.Empty),
            StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < BusinessStepReturnParameters.Count; index++)
        {
            string returnValueName = BusinessStepReturnParameters[index].Value?.Trim() ?? string.Empty;
            SchemeBusinessStepParameterItem? previousParameter = previousReturnParameters.FirstOrDefault(parameter =>
                string.Equals(parameter.Value?.Trim(), returnValueName, StringComparison.OrdinalIgnoreCase));
            if (previousParameter is not null)
            {
                previousParameter.IsUsed = true;
                BusinessStepReturnParameters[index] = previousParameter;
            }
        }

        foreach (SchemeBusinessStepParameterItem legacyParameter in previousReturnParameters.Where(parameter =>
                     !currentReturnNames.Contains(parameter.Value?.Trim() ?? string.Empty)))
        {
            legacyParameter.IsUsed = false;
            BusinessStepReturnParameters.Add(legacyParameter);
        }
    }

    public ICollectionView SchemesView { get; private set; } = null!;

    /// <summary>
    /// 批量业务抽屉中经过名称筛选的内置业务视图。
    /// </summary>
    public ICollectionView BatchBusinessStepsView { get; private set; } = null!;

    public string CurrentSchemeStepName => SelectedSchemeStep?.DisplayName ?? string.Empty;

    /// <summary>
    /// 是否显示方案业务参数配置抽屉。
    /// </summary>
    public bool IsBusinessStepParameterDrawerOpen
    {
        get => _isBusinessStepParameterDrawerOpen;
        private set => SetField(ref _isBusinessStepParameterDrawerOpen, value);
    }

    /// <summary>
    /// 是否显示批量业务浏览抽屉。
    /// </summary>
    public bool IsBatchBusinessStepDrawerOpen
    {
        get => _isBatchBusinessStepDrawerOpen;
        private set => SetField(ref _isBatchBusinessStepDrawerOpen, value);
    }

    /// <summary>
    /// 批量业务抽屉中的名称筛选文本。
    /// </summary>
    public string BatchBusinessStepSearchText
    {
        get => _batchBusinessStepSearchText;
        set
        {
            if (SetField(ref _batchBusinessStepSearchText, value ?? string.Empty))
            {
                BatchBusinessStepsView.Refresh();
            }
        }
    }

    /// <summary>
    /// 抽屉中正在编辑的业务副本；保存前不会修改方案集合。
    /// </summary>
    public SchemeBusinessStepItem? EditingSchemeBusinessStep
    {
        get => _editingSchemeBusinessStep;
        private set => SetField(ref _editingSchemeBusinessStep, value);
    }

    #endregion

    #region 当前选择与搜索

    #region 搜索文本

    private string _searchText = string.Empty;


    /// 搜索文本。
    /// </summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetField(ref _searchText, value ?? string.Empty))
            {
                return;
            }

            SchemesView.Refresh();
        }
    }

    #endregion

    #region 当前方案

    private SchemeProfile? _selectedScheme;

    /// <summary>
    /// 当前方案。
    /// </summary>
    public SchemeProfile? SelectedScheme
    {
        get => _selectedScheme;
        set
        {
            if (ReferenceEquals(_selectedScheme, value))
            {
                return;
            }

            if (_selectedScheme is not null)
            {
                _selectedScheme.PropertyChanged -= SelectedScheme_PropertyChanged;
            }

            _selectedScheme = value;

            if (_selectedScheme is not null)
            {
                _selectedScheme.PropertyChanged += SelectedScheme_PropertyChanged;
            }

            SelectedSchemeStep = _selectedScheme?.Steps.FirstOrDefault();
            OnPropertyChanged();
            RaisePageSummaryChanged();
            RaiseCommandStatesChanged();
        }
    }

    #endregion

    #region 当前方案业务

    private SchemeBusinessStepItem? _selectedSchemeStep;

    /// <summary>
    /// 当前方案业务。
    /// </summary>
    public SchemeBusinessStepItem? SelectedSchemeStep
    {
        get => _selectedSchemeStep;
        set
        {
            if (ReferenceEquals(_selectedSchemeStep, value))
            {
                return;
            }

            // 右侧参数表格直接编辑页面集合，切换业务前必须先回写旧业务，避免被新业务默认值覆盖。
            SaveDisplayedParametersToSelectedSchemeStep();
            if (_selectedSchemeStep is not null)
            {
                _selectedSchemeStep.PropertyChanged -= SelectedSchemeStep_PropertyChanged;
            }

            _selectedSchemeStep = value;

            if (_selectedSchemeStep is not null)
            {
                _selectedSchemeStep.PropertyChanged += SelectedSchemeStep_PropertyChanged;
            }

            // 表格选中业务切换时先生成最新默认参数，再按参数名称合并方案业务已保存的数据。
            // 已存在的名称保留实例值，仅补充内置业务后来新增的参数名称。
            BusinessStepInputParameters.Clear();
            BusinessStepReturnParameters.Clear();
            if (_selectedSchemeStep is not null)
            {
                // 每次切换方案业务都重新加载业务配置，确保参数结构来自当前最新内置业务。
                RefreshBusinessProfiles();
                SelectBusinessProfile(_selectedSchemeStep.BusinessName);
                if (_selectedSchemeStep.InputParameters.Count > 0)
                {
                    List<SchemeBusinessStepParameterItem> savedInputParameters = _selectedSchemeStep.InputParameters
                        .DistinctBy(
                            parameter => parameter.Name?.Trim() ?? string.Empty,
                            StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    HashSet<string> defaultInputNames = new(
                        BusinessStepInputParameters.Select(parameter => parameter.Name?.Trim() ?? string.Empty),
                        StringComparer.OrdinalIgnoreCase);

                    for (int index = 0; index < BusinessStepInputParameters.Count; index++)
                    {
                        string parameterName = BusinessStepInputParameters[index].Name?.Trim() ?? string.Empty;
                        SchemeBusinessStepParameterItem? savedParameter = savedInputParameters.FirstOrDefault(parameter =>
                            string.Equals(parameter.Name?.Trim(), parameterName, StringComparison.OrdinalIgnoreCase));
                        if (savedParameter is not null)
                        {
                            savedParameter.IsUsed = true;
                            BusinessStepInputParameters[index] = savedParameter.Clone();
                        }
                    }

                    foreach (SchemeBusinessStepParameterItem savedParameter in savedInputParameters.Where(parameter =>
                                 !defaultInputNames.Contains(parameter.Name?.Trim() ?? string.Empty)))
                    {
                        savedParameter.IsUsed = false;
                        BusinessStepInputParameters.Add(savedParameter.Clone());
                    }
                }

                if (_selectedSchemeStep.ReturnParameters.Count > 0)
                {
                    List<SchemeBusinessStepParameterItem> savedReturnParameters = _selectedSchemeStep.ReturnParameters
                        .DistinctBy(
                            parameter => parameter.Value?.Trim() ?? string.Empty,
                            StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    HashSet<string> defaultReturnNames = new(
                        BusinessStepReturnParameters.Select(parameter => parameter.Value?.Trim() ?? string.Empty),
                        StringComparer.OrdinalIgnoreCase);

                    for (int index = 0; index < BusinessStepReturnParameters.Count; index++)
                    {
                        string returnValueName = BusinessStepReturnParameters[index].Value?.Trim() ?? string.Empty;
                        SchemeBusinessStepParameterItem? savedParameter = savedReturnParameters.FirstOrDefault(parameter =>
                            string.Equals(parameter.Value?.Trim(), returnValueName, StringComparison.OrdinalIgnoreCase));
                        if (savedParameter is not null)
                        {
                            savedParameter.IsUsed = true;
                            BusinessStepReturnParameters[index] = savedParameter.Clone();
                        }
                    }

                    foreach (SchemeBusinessStepParameterItem savedParameter in savedReturnParameters.Where(parameter =>
                                 !defaultReturnNames.Contains(parameter.Value?.Trim() ?? string.Empty)))
                    {
                        savedParameter.IsUsed = false;
                        BusinessStepReturnParameters.Add(savedParameter.Clone());
                    }
                }
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentSchemeStepName));
            OnPropertyChanged(nameof(AreAllSchemeStepsStartupEnabled));
            RaiseCommandStatesChanged();
        }
    }

    #endregion

    #endregion

    #region 页面展示属性

    #region 页面状态文本

    private string _pageStatusText = "等待编辑";

    /// <summary>
    /// 页面状态文本。
    /// </summary>
    public string PageStatusText
    {
        get => _pageStatusText;
        private set => SetField(ref _pageStatusText, value);
    }

    #endregion

    #region 页面状态颜色

    private Brush _pageStatusBrush = NeutralBrush;

    /// <summary>
    /// 页面状态颜色。
    /// </summary>
    public Brush PageStatusBrush
    {
        get => _pageStatusBrush;
        private set => SetField(ref _pageStatusBrush, value);
    }

    #endregion

    #region 方案业务启用列头的全选状态
    /// <summary>
    /// 方案业务启用列头的全选状态。
    /// </summary>
    public bool AreAllSchemeStepsStartupEnabled
    {
        get => SelectedScheme is not null &&
               SelectedScheme.Steps.Count > 0 &&
               SelectedScheme.Steps.All(step => step.IsStartupEnabled);
        set
        {
            if (SelectedScheme is null)
            {
                return;
            }

            foreach (SchemeBusinessStepItem step in SelectedScheme.Steps
                         .Where(step => step.IsStartupEnabled != value)
                         .ToList())
            {
                step.IsStartupEnabled = value;
            }

            OnPropertyChanged();
            RaiseCommandStatesChanged();
        }
    }
    #endregion

    #endregion

    #region 命令属性
    /// <summary>
    /// 新增方案。
    /// </summary>
    public ICommand NewSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 复制当前选中的方案。
    /// </summary>
    public ICommand DuplicateSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 删除当前选中的方案。
    /// </summary>
    public ICommand DeleteSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 保存全部方案配置。
    /// </summary>
    public ICommand SaveSchemesCommand { get; private set; } = null!;

    /// <summary>
    /// 从文件导入方案并加入方案列表。
    /// </summary>
    public ICommand ImportSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 将当前选中的方案导出到文件。
    /// </summary>
    public ICommand ExportSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 打开命令参数所对应方案的判断条件编辑抽屉。
    /// </summary>
    public ICommand OpenConditionEditorCommand { get; private set; } = null!;

    /// <summary>
    /// 向当前方案新增一个业务。
    /// </summary>
    public ICommand AddBusinessStepToSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 打开批量业务浏览抽屉。
    /// </summary>
    public ICommand OpenBatchBusinessStepDrawerCommand { get; private set; } = null!;

    /// <summary>
    /// 关闭批量业务浏览抽屉。
    /// </summary>
    public ICommand CloseBatchBusinessStepDrawerCommand { get; private set; } = null!;

    /// <summary>
    /// 从当前方案移除选中的业务。
    /// </summary>
    public ICommand RemoveBusinessStepFromSchemeCommand { get; private set; } = null!;

    /// <summary>
    /// 打开当前方案业务的参数配置抽屉。
    /// </summary>
    public ICommand OpenBusinessStepParameterDrawerCommand { get; private set; } = null!;

    /// <summary>
    /// 关闭方案业务参数配置抽屉。
    /// </summary>
    public ICommand CloseBusinessStepParameterDrawerCommand { get; private set; } = null!;

    /// <summary>
    /// 保存业务编辑副本，并在新建时插入方案集合。
    /// </summary>
    public ICommand SaveBusinessStepParameterDrawerCommand { get; private set; } = null!;

    /// <summary>
    /// 清理当前业务中已经标记为不使用的输入参数和返回参数。
    /// </summary>
    public ICommand CleanupUnusedParametersCommand { get; private set; } = null!;

    #endregion

    #region 属性联动

    /// <summary>
    /// 方案自身属性变化时，刷新页面统计与筛选。
    /// </summary>
    private void SelectedScheme_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SchemeProfile.StepCount)
            or nameof(SchemeProfile.SchemeName)
            or nameof(SchemeProfile.LastModifiedAt)
            or nameof(SchemeProfile.LastModifiedText))
        {
            RaisePageSummaryChanged();
        }

        if (e.PropertyName is nameof(SchemeProfile.StepCount)
            or nameof(SchemeProfile.Steps))
        {
            SchemesView.Refresh();
        }

        if (e.PropertyName == nameof(SchemeProfile.Steps))
        {
            OnPropertyChanged(nameof(AreAllSchemeStepsStartupEnabled));
        }
    }

    /// <summary>
    /// 当前选中方案业务变化时，同步右侧步骤编辑器与统计信息。
    /// </summary>
    private void SelectedSchemeStep_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SchemeBusinessStepItem.DisplayName))
        {
            OnPropertyChanged(nameof(CurrentSchemeStepName));
        }

        if (e.PropertyName is nameof(SchemeBusinessStepItem.IsStartupEnabled))
        {
            OnPropertyChanged(nameof(AreAllSchemeStepsStartupEnabled));
        }
    }

    public static WorkStepOperation CreateDefaultOperation()
    {
        return new WorkStepOperation
        {
            OperationObjectName = "System",
            PCommandName = string.Empty,
            LuaScript = string.Empty,
            DelayMilliseconds = 0,
            IsEditParameter = false
        };
    }

    private void RaisePageSummaryChanged()
    {
        OnPropertyChanged(nameof(AreAllSchemeStepsStartupEnabled));
    }

    #endregion

    #region 构造与初始化

    public SchemeConfigurationViewModel()
    {
        ConditionEditor = new SchemeConditionEditorViewModel();
        ConditionEditor.ParametersSaved += ConditionEditor_ParametersSaved;
        Schemes.CollectionChanged += Schemes_CollectionChanged;
        SchemesView = CollectionViewSource.GetDefaultView(Schemes);
        SchemesView.Filter = FilterSchemes;
        // 使用独立视图，避免抽屉筛选影响业务类型下拉框中的完整名称集合。
        BatchBusinessStepsView = new CollectionViewSource { Source = BusinessNameOptions }.View;
        BatchBusinessStepsView.Filter = item => item is string businessName &&
            (string.IsNullOrWhiteSpace(BatchBusinessStepSearchText) ||
             businessName.Contains(BatchBusinessStepSearchText.Trim(), StringComparison.OrdinalIgnoreCase));
        InitializeCommands();
        SelectedScheme = Schemes.FirstOrDefault();
        SetPageStatus(
            Schemes.Count == 0 ? "暂无方案配置，请点击新增。" : $"已加载 {Schemes.Count} 个方案。",
            NeutralBrush);
    }

    /// <summary>
    /// 初始化页面命令。
    /// </summary>
    private void InitializeCommands()
    {
        NewSchemeCommand = new RelayCommand(_ => NewScheme());
        DuplicateSchemeCommand = new RelayCommand(_ => DuplicateSelectedScheme(), _ => SelectedScheme is not null);
        DeleteSchemeCommand = new RelayCommand(_ => DeleteSelectedScheme(), _ => SelectedScheme is not null);
        SaveSchemesCommand = new RelayCommand(_ => SaveSchemes());
        ImportSchemeCommand = new RelayCommand(_ => ImportScheme());
        ExportSchemeCommand = new RelayCommand(_ => ExportSelectedScheme(), _ => SelectedScheme is not null);
        OpenConditionEditorCommand = new AsyncRelayCommand(
            async parameter =>
            {
                if (parameter is SchemeProfile scheme)
                {
                    // 判断条件始终对应当前方案；按钮位于方案卡片内时，先同步当前选中方案。
                    if (!ReferenceEquals(SelectedScheme, scheme))
                    {
                        SelectedScheme = scheme;
                    }

                    // 右侧参数表格使用独立页面集合，打开判断条件前先回写当前方案业务。
                    SaveDisplayedParametersToSelectedSchemeStep();
                    if (SelectedScheme is not null)
                    {
                        // 判断条件配置面向方案中的全部业务，打开前重新读取业务配置，确保新增参数能够立即参与合并。
                        RefreshBusinessProfiles();
                        LoadingOverlayService.Show("正在加载判断条件配置…");
                        try
                        {
                            // 先让主窗口完成遮罩首帧渲染，再生成判断条件数据，避免点击后出现界面无响应的观感。
                            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                                () => { },
                                DispatcherPriority.Render);
                            await ConditionEditor.OpenAsync(SelectedScheme, _businessProfiles);

                            // 弹框数据和首帧布局完成后再关闭遮罩，用户看到的即为可操作的完整界面。
                            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                                () => { },
                                DispatcherPriority.ContextIdle);
                        }
                        finally
                        {
                            LoadingOverlayService.Close();
                        }
                    }
                }
            });
        AddBusinessStepToSchemeCommand = new RelayCommand(_ => AddBusinessStepToScheme(), _ => SelectedScheme is not null);
        OpenBatchBusinessStepDrawerCommand = new RelayCommand(
            _ =>
            {
                RefreshBusinessProfiles();
                BatchBusinessStepSearchText = string.Empty;
                IsBatchBusinessStepDrawerOpen = true;
            });
        CloseBatchBusinessStepDrawerCommand = new RelayCommand(_ => IsBatchBusinessStepDrawerOpen = false);
        RemoveBusinessStepFromSchemeCommand = new RelayCommand(
            _ => RemoveSelectedSchemeStep(),
            _ => SelectedScheme is not null && (SelectedSchemeStep is not null || SelectedScheme.Steps.Any(step => step.IsChecked)));
        OpenBusinessStepParameterDrawerCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is SchemeBusinessStepItem businessProfile)
                {
                    RefreshBusinessProfiles();
                    SelectedSchemeStep = businessProfile;
                    _originalSchemeBusinessStep = businessProfile;
                    _isNewSchemeBusinessStep = false;
                    EditingSchemeBusinessStep = businessProfile.Clone();
                }

                if (EditingSchemeBusinessStep is not null)
                {
                    IsBusinessStepParameterDrawerOpen = true;
                }
            });
        CloseBusinessStepParameterDrawerCommand = new RelayCommand(_ => CloseBusinessStepParameterDrawer());
        SaveBusinessStepParameterDrawerCommand = new RelayCommand(_ => SaveBusinessStepParameterDrawer());
        CleanupUnusedParametersCommand = new RelayCommand(_ => CleanupUnusedParameters());
    }

    #endregion

    #region 判断条件参数同步

    /// <summary>
    /// 判断条件保存后刷新当前选中业务的页面参数副本，避免保存方案时旧副本覆盖新值。
    /// </summary>
    private void ConditionEditor_ParametersSaved(SchemeProfile scheme)
    {
        if (!ReferenceEquals(SelectedScheme, scheme) || SelectedSchemeStep is null)
        {
            return;
        }

        BusinessStepInputParameters.Clear();
        foreach (SchemeBusinessStepParameterItem parameter in SelectedSchemeStep.InputParameters)
        {
            BusinessStepInputParameters.Add(parameter.Clone());
        }

        BusinessStepReturnParameters.Clear();
        foreach (SchemeBusinessStepParameterItem parameter in SelectedSchemeStep.ReturnParameters)
        {
            BusinessStepReturnParameters.Add(parameter.Clone());
        }
    }

    #endregion

    #region 方案配置命令

    /// <summary>
    /// 清理切换内置业务后遗留且不再使用的输入参数和返回参数。
    /// </summary>
    private void CleanupUnusedParameters()
    {
        int removedCount = BusinessStepInputParameters.Count(parameter => !parameter.IsUsed) +
                           BusinessStepReturnParameters.Count(parameter => !parameter.IsUsed);

        // 反向移除集合项，避免删除过程中索引移动导致遗漏。
        for (int index = BusinessStepInputParameters.Count - 1; index >= 0; index--)
        {
            if (!BusinessStepInputParameters[index].IsUsed)
            {
                BusinessStepInputParameters.RemoveAt(index);
            }
        }

        for (int index = BusinessStepReturnParameters.Count - 1; index >= 0; index--)
        {
            if (!BusinessStepReturnParameters[index].IsUsed)
            {
                BusinessStepReturnParameters.RemoveAt(index);
            }
        }

        SetPageStatus(
            removedCount > 0 ? $"已清理 {removedCount} 个无用参数。" : "当前没有需要清理的无用参数。",
            removedCount > 0 ? SuccessBrush : WarningBrush);
    }

    /// <summary>
    /// 新增一个默认方案并立即选中。
    /// </summary>
    private void NewScheme()
    {
        if (!CanRunCreateOrCopyCommand())
        {
            return;
        }

        SchemeProfile scheme = new()
        {
            SchemeName = GenerateUniqueSchemeName("方案")
        };
        Schemes.Add(scheme);
        SelectCreatedScheme(scheme);
        SetPageStatus("已新增方案。", SuccessBrush);
    }

    /// <summary>
    /// 复制当前选中的方案及其业务。
    /// </summary>
    private void DuplicateSelectedScheme()
    {
        if (!CanRunCreateOrCopyCommand() || SelectedScheme is null)
        {
            return;
        }

        SchemeProfile scheme = CreateCopyScheme(SelectedScheme);
        Schemes.Add(scheme);
        SelectCreatedScheme(scheme);
        SetPageStatus($"已复制方案：{scheme.SchemeName}。", SuccessBrush);
    }

    /// <summary>
    /// 删除当前选中的方案。
    /// </summary>
    private void DeleteSelectedScheme()
    {
        if (SelectedScheme is null)
        {
            return;
        }

        int index = Schemes.IndexOf(SelectedScheme);

        Schemes.Remove(SelectedScheme);
        SelectedScheme = Schemes.Count == 0
            ? null
            : Schemes[Math.Clamp(index, 0, Schemes.Count - 1)];

        SetPageStatus("已删除方案，保存后生效。", WarningBrush);
    }

    /// <summary>
    /// 保存全部方案配置。
    /// </summary>
    private void SaveSchemes()
    {
        // 页面右侧参数表格不属于业务编辑抽屉，保存方案前同步当前显示参数。
        SaveDisplayedParametersToSelectedSchemeStep();
        if (!ValidateSchemes(out string message))
        {
            SetPageStatus(message, WarningBrush);
            return;
        }

        List<(SchemeProfile Scheme, DateTime PreviousTime)> modifiedSchemes = Schemes
            .Where(scheme => scheme.IsModified)
            .Select(scheme => (scheme, scheme.LastModifiedAt))
            .ToList();
        DateTime savedAt = DateTime.Now;

        // 保存文件前写入时间，确保落盘数据与界面一致；保存失败时恢复原时间和未保存状态。
        foreach ((SchemeProfile scheme, _) in modifiedSchemes)
        {
            scheme.LastModifiedAt = savedAt;
        }

        try
        {
            SchemeConfigurationStore.SaveCatalog(_catalog);
            foreach ((SchemeProfile scheme, _) in modifiedSchemes)
            {
                scheme.AcceptChanges(savedAt);
            }
        }
        catch
        {
            foreach ((SchemeProfile scheme, DateTime previousTime) in modifiedSchemes)
            {
                scheme.LastModifiedAt = previousTime;
                scheme.MarkModified();
            }

            throw;
        }

        SetPageStatus($"已保存 {Schemes.Count} 个方案。", SuccessBrush);
    }

    #endregion

    #region 方案导入导出

    /// <summary>
    /// 从方案文件导入方案：读取 JSON、重新生成唯一标识与名称后加入方案列表并保存。
    /// </summary>
    private void ImportScheme()
    {
        OpenFileDialog dialog = new()
        {
            Filter = "方案文件 (*.scheme.json)|*.scheme.json|JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = ".scheme.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            SchemeProfile? imported = SchemeConfigurationStore.LoadSchemeFromFile(dialog.FileName);
            if (imported is null)
            {
                SetPageStatus("导入方案失败：文件内容不是有效的方案配置。", WarningBrush);
                return;
            }

            // 重新生成唯一标识并生成不与现有方案重名的名称，避免与当前配置冲突。
            imported.Id = Guid.NewGuid().ToString("N");
            imported.SchemeName = GenerateImportedSchemeName(imported.SchemeName);
            imported.LastModifiedAt = DateTime.Now;

            Schemes.Add(imported);
            SchemeConfigurationStore.SaveCatalog(_catalog);
            SelectCreatedScheme(imported);
            SetPageStatus($"已导入方案：{imported.SchemeName}。", SuccessBrush);
        }
        catch (Exception ex)
        {
            SetPageStatus($"导入方案失败：{ex.Message}", WarningBrush);
        }
    }

    /// <summary>
    /// 将当前选中的方案导出到用户指定的文件。
    /// </summary>
    private void ExportSelectedScheme()
    {
        if (SelectedScheme is null)
        {
            return;
        }

        SaveFileDialog dialog = new()
        {
            Filter = "方案文件 (*.scheme.json)|*.scheme.json|JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = ".scheme.json",
            FileName = $"{SchemeConfigurationStore.SanitizeFileName(SelectedScheme.SchemeName)}.scheme.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            SchemeConfigurationStore.SaveSchemeToFile(SelectedScheme, dialog.FileName);
            SetPageStatus($"已导出方案：{dialog.FileName}", SuccessBrush);
        }
        catch (Exception ex)
        {
            SetPageStatus($"导出方案失败：{ex.Message}", WarningBrush);
        }
    }

    /// <summary>
    /// 为导入的方案生成列表内唯一名称：重名时追加递增序号。
    /// </summary>
    /// <param name="baseName">导入文件中的原方案名称。</param>
    private string GenerateImportedSchemeName(string baseName)
    {
        HashSet<string> existingNames = new(Schemes.Select(scheme => scheme.SchemeName), StringComparer.OrdinalIgnoreCase);
        string normalizedName = string.IsNullOrWhiteSpace(baseName) ? "方案" : baseName.Trim();
        if (!existingNames.Contains(normalizedName))
        {
            return normalizedName;
        }

        for (int index = 2; ; index++)
        {
            string candidate = $"{normalizedName} {index}";
            if (!existingNames.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    #endregion

    #region 方案业务命令

    /// <summary>
    /// 在当前方案中新增业务。
    /// </summary>
    private void AddBusinessStepToScheme()
    {
        if (SelectedScheme is null)
        {
            return;
        }

        SaveDisplayedParametersToSelectedSchemeStep();
        RefreshBusinessProfiles();
        EditingSchemeBusinessStep = new SchemeBusinessStepItem
        {
            DisplayName = GenerateUniqueSchemeStepName("业务"),
            IsStartupEnabled = true
        };
        _originalSchemeBusinessStep = null;
        _isNewSchemeBusinessStep = true;
        BusinessStepInputParameters.Clear();
        BusinessStepReturnParameters.Clear();
        IsBusinessStepParameterDrawerOpen = true;
    }

    /// <summary>
    /// 将右侧参数表格当前显示的数据回写到选中的方案业务实例。
    /// </summary>
    private void SaveDisplayedParametersToSelectedSchemeStep()
    {
        if (_selectedSchemeStep is null)
        {
            return;
        }

        _selectedSchemeStep.InputParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(
            BusinessStepInputParameters.Select(parameter => parameter.Clone()));
        _selectedSchemeStep.ReturnParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(
            BusinessStepReturnParameters.Select(parameter => parameter.Clone()));
    }

    /// <summary>
    /// 将指定内置业务复制为方案业务，并按表格拖放位置插入当前方案。
    /// </summary>
    /// <param name="businessName">内置业务名称。</param>
    /// <param name="targetSchemeStep">拖放命中的目标方案业务；为空时追加到末尾。</param>
    /// <param name="insertAfter">是否插入目标业务之后。</param>
    public void AddBusinessProfileToScheme(
        string businessName,
        SchemeBusinessStepItem? targetSchemeStep,
        bool insertAfter)
    {
        if (SelectedScheme is null || string.IsNullOrWhiteSpace(businessName))
        {
            return;
        }

        BusinessProfile? businessProfile = _businessProfiles.FirstOrDefault(businessProfile =>
            string.Equals(businessProfile.Name, businessName, StringComparison.OrdinalIgnoreCase));
        if (businessProfile is null)
        {
            SetPageStatus($"未找到内置业务：{businessName}。", WarningBrush);
            return;
        }

        // 复用现有参数生成规则，并为方案业务保存独立副本，避免后续编辑影响内置业务配置。
        SelectBusinessProfile(businessProfile.Name);
        SchemeBusinessStepItem newBusinessStep = new()
        {
            DisplayName = businessProfile.Name,
            BusinessName = businessProfile.Name,
            IsStartupEnabled = true,
            InputParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(
                BusinessStepInputParameters.Select(parameter => parameter.Clone())),
            ReturnParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(
                BusinessStepReturnParameters.Select(parameter => parameter.Clone()))
        };

        ObservableCollection<SchemeBusinessStepItem> schemeSteps = SelectedScheme.Steps;
        int targetIndex = targetSchemeStep is null ? -1 : schemeSteps.IndexOf(targetSchemeStep);
        int insertIndex = targetIndex < 0
            ? schemeSteps.Count
            : Math.Clamp(targetIndex + (insertAfter ? 1 : 0), 0, schemeSteps.Count);
        schemeSteps.Insert(insertIndex, newBusinessStep);
        RefreshSchemeStepNumbers();
        SelectedSchemeStep = newBusinessStep;
        SetPageStatus($"已添加内置业务：{businessProfile.Name}。", SuccessBrush);
        RaiseCommandStatesChanged();
    }

    /// <summary>
    /// 从业务配置重新加载内置业务及名称集合，确保方案新增、编辑时使用最新配置。
    /// </summary>
    private void RefreshBusinessProfiles()
    {
        ObservableCollection<BusinessProfile> latestBusinessProfiles = BusinessConfigurationStore.Load();
        _businessProfiles.Clear();
        foreach (BusinessProfile businessProfile in latestBusinessProfiles)
        {
            _businessProfiles.Add(businessProfile);
        }

        BusinessNameOptions.Clear();
        foreach (string businessName in latestBusinessProfiles
                     .Select(businessProfile => businessProfile.Name)
                     .Where(name => !string.IsNullOrWhiteSpace(name))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(name => name))
        {
            BusinessNameOptions.Add(businessName);
        }
    }

    /// <summary>当前方案中的业务是否全部被勾选。</summary>
    public bool AreAllSchemeStepsChecked
    {
        get => SelectedScheme is not null && SelectedScheme.Steps.Count > 0 && SelectedScheme.Steps.All(step => step.IsChecked);
        set
        {
            if (SelectedScheme is null) return;
            foreach (SchemeBusinessStepItem step in SelectedScheme.Steps) step.IsChecked = value;
            OnPropertyChanged();
            RaiseCommandStatesChanged();
        }
    }

    /// <summary>
    /// 保存业务抽屉中的编辑副本；新增业务只在此处写入方案集合。
    /// </summary>
    private void SaveBusinessStepParameterDrawer()
    {
        if (SelectedScheme is null || EditingSchemeBusinessStep is null ||
            string.IsNullOrWhiteSpace(EditingSchemeBusinessStep.DisplayName))
        {
            SetPageStatus("业务名称不能为空。", WarningBrush);
            return;
        }

        string selectedBusinessName = EditingSchemeBusinessStep.BusinessName?.Trim() ?? string.Empty;
        bool isBusinessNameChanged = _isNewSchemeBusinessStep ||
            (_originalSchemeBusinessStep is not null &&
             !string.Equals(
                 _originalSchemeBusinessStep.BusinessName?.Trim(),
                 selectedBusinessName,
                 StringComparison.OrdinalIgnoreCase));

        // 新增业务或改变引用的业务时，必须关联一个实际存在的业务配置。
        if (isBusinessNameChanged &&
            (string.IsNullOrWhiteSpace(selectedBusinessName) ||
             !_businessProfiles.Any(businessProfile => string.Equals(
                 businessProfile.Name,
                 selectedBusinessName,
                 StringComparison.OrdinalIgnoreCase))))
        {
            SetPageStatus("请选择业务后再保存。", WarningBrush);
            return;
        }

        // 下拉框改变时不立即影响参数；确认保存后再合并新业务与已有参数。
        if (isBusinessNameChanged)
        {
            SwitchBusinessProfile(selectedBusinessName);
        }

        if (_isNewSchemeBusinessStep)
        {
            EditingSchemeBusinessStep.InputParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(BusinessStepInputParameters.Select(item => item.Clone()));
            EditingSchemeBusinessStep.ReturnParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(BusinessStepReturnParameters.Select(item => item.Clone()));
            SchemeBusinessStepItem newBusinessStep = EditingSchemeBusinessStep.Clone();
            SelectedScheme.Steps.Add(newBusinessStep);
            RefreshSchemeStepNumbers();
            SelectedSchemeStep = newBusinessStep;
        }
        else if (_originalSchemeBusinessStep is not null)
        {
            int targetNumber = EditingSchemeBusinessStep.Num;
            _originalSchemeBusinessStep.DisplayName = EditingSchemeBusinessStep.DisplayName;
            _originalSchemeBusinessStep.BusinessName = selectedBusinessName;
            _originalSchemeBusinessStep.IsStartupEnabled = EditingSchemeBusinessStep.IsStartupEnabled;
            _originalSchemeBusinessStep.IsReTestEnabled = EditingSchemeBusinessStep.IsReTestEnabled;
            _originalSchemeBusinessStep.ReTestCount = EditingSchemeBusinessStep.ReTestCount;
            _originalSchemeBusinessStep.IsConfirmReTest = EditingSchemeBusinessStep.IsConfirmReTest;
            _originalSchemeBusinessStep.InputParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(BusinessStepInputParameters.Select(item => item.Clone()));
            _originalSchemeBusinessStep.ReturnParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(BusinessStepReturnParameters.Select(item => item.Clone()));
            MoveSchemeStepToNumber(_originalSchemeBusinessStep, targetNumber);
        }

        SetPageStatus($"已保存业务：{EditingSchemeBusinessStep.DisplayName}。", SuccessBrush);
        CloseBusinessStepParameterDrawer();
    }

    /// <summary>
    /// 关闭抽屉并丢弃尚未保存的编辑副本。
    /// </summary>
    private void CloseBusinessStepParameterDrawer()
    {
        IsBusinessStepParameterDrawerOpen = false;
        EditingSchemeBusinessStep = null;
        _originalSchemeBusinessStep = null;
        _isNewSchemeBusinessStep = false;
    }

    /// <summary>
    /// 删除当前选中的方案业务。
    /// </summary>
    private void RemoveSelectedSchemeStep()
    {
        if (SelectedScheme is null)
        {
            return;
        }

        List<SchemeBusinessStepItem> stepsToRemove = SelectedScheme.Steps.Where(step => step.IsChecked).ToList();
        if (stepsToRemove.Count == 0 && SelectedSchemeStep is not null) stepsToRemove.Add(SelectedSchemeStep);
        if (stepsToRemove.Count == 0) return;
        int index = stepsToRemove.Select(SelectedScheme.Steps.IndexOf).Where(item => item >= 0).DefaultIfEmpty(0).Min();
        foreach (SchemeBusinessStepItem step in stepsToRemove) SelectedScheme.Steps.Remove(step);
        SelectedSchemeStep = SelectedScheme.Steps.Count == 0
            ? null
            : SelectedScheme.Steps[Math.Clamp(index, 0, SelectedScheme.Steps.Count - 1)];

        RefreshSchemeStepNumbers();
        SetPageStatus($"已删除 {stepsToRemove.Count} 个方案业务。", WarningBrush);
    }

    /// <summary>
    /// 调整方案业务顺序。
    /// </summary>
    public void MoveSchemeStep(SchemeBusinessStepItem draggedSchemeStep, SchemeBusinessStepItem targetSchemeStep, bool insertAfter)
    {
        if (SelectedScheme is null)
        {
            return;
        }

        ObservableCollection<SchemeBusinessStepItem> steps = SelectedScheme.Steps;
        int oldIndex = steps.IndexOf(draggedSchemeStep);
        int targetIndex = steps.IndexOf(targetSchemeStep);
        if (oldIndex < 0 || targetIndex < 0 || oldIndex == targetIndex)
        {
            return;
        }

        int newIndex = targetIndex + (insertAfter ? 1 : 0);
        if (oldIndex < newIndex)
        {
            newIndex--;
        }

        newIndex = Math.Clamp(newIndex, 0, steps.Count - 1);
        if (oldIndex == newIndex)
        {
            return;
        }

        steps.Move(oldIndex, newIndex);
        RefreshSchemeStepNumbers();
        SelectedSchemeStep = draggedSchemeStep;
        SetPageStatus("已调整业务顺序。", SuccessBrush);
        RaiseCommandStatesChanged();
    }

    /// <summary>
    /// 将编辑业务输入的序号解释为目标位置，并在移动后统一生成连续序号。
    /// 处理方式与业务配置页面的步骤序号排序保持一致。
    /// </summary>
    public void MoveSchemeStepToNumber(SchemeBusinessStepItem businessProfile, int targetNumber)
    {
        if (SelectedScheme is null || !SelectedScheme.Steps.Contains(businessProfile))
        {
            return;
        }

        ObservableCollection<SchemeBusinessStepItem> steps = SelectedScheme.Steps;
        int oldIndex = steps.IndexOf(businessProfile);
        int targetIndex = Math.Clamp(targetNumber - 1, 0, steps.Count - 1);
        if (oldIndex != targetIndex)
        {
            steps.Move(oldIndex, targetIndex);
        }

        // 即使目标位置未变化，也重新编号，以修复输入的重复、零值或越界序号。
        RefreshSchemeStepNumbers();
        SelectedSchemeStep = businessProfile;
    }

    /// <summary>按照当前集合顺序连续刷新方案业务序号。</summary>
    private void RefreshSchemeStepNumbers()
    {
        if (SelectedScheme is null) return;
        for (int index = 0; index < SelectedScheme.Steps.Count; index++)
        {
            SelectedScheme.Steps[index].Num = index + 1;
        }
    }

    #endregion

    #region 校验与搜索

    /// <summary>
    /// 保存前校验方案数据。
    /// </summary>
    private bool ValidateSchemes(out string message)
    {
        if (Schemes.Count == 0)
        {
            message = "请至少保留一个方案。";
            return false;
        }

        HashSet<string> schemeNames = new(StringComparer.OrdinalIgnoreCase);

        foreach (SchemeProfile scheme in Schemes)
        {
            if (string.IsNullOrWhiteSpace(scheme.SchemeName))
            {
                message = "方案名称不能为空。";
                return false;
            }

            if (!schemeNames.Add(scheme.SchemeName.Trim()))
            {
                message = $"方案名称重复：{scheme.SchemeName}";
                return false;
            }

            foreach (SchemeBusinessStepItem schemeStep in scheme.Steps)
            {
                if (string.IsNullOrWhiteSpace(schemeStep.DisplayName))
                {
                    message = $"方案“{scheme.SchemeName}”存在未命名业务。";
                    return false;
                }
            }
        }

        message = string.Empty;
        return true;
    }

    /// <summary>
    /// 按关键字过滤方案列表。
    /// </summary>
    private bool FilterSchemes(object item)
    {
        if (item is not SchemeProfile scheme)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        string keyword = SearchText.Trim();
        return Contains(scheme.SchemeName, keyword) ||
               scheme.Steps.Any(step =>
                   Contains(step.DisplayName, keyword) ||
                   _businessProfiles.FirstOrDefault(businessProfile => string.Equals(
                           businessProfile.Name,
                           step.BusinessName,
                           StringComparison.OrdinalIgnoreCase))?
                       .Operations.Any(operation => Contains(operation.Summary, keyword)) == true);
    }

    private static bool Contains(string? source, string keyword)
    {
        return source?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    #endregion

    #region 工厂与命名

    /// <summary>
    /// 深拷贝指定方案及其方案业务。
    /// </summary>
    private SchemeProfile CreateCopyScheme(SchemeProfile source)
    {
        return new SchemeProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            SchemeName = GenerateCopySchemeName(source.SchemeName),
            Steps = new ObservableCollection<SchemeBusinessStepItem>(
                source.Steps.Select(step =>
                {
                    SchemeBusinessStepItem clone = step.Clone();
                    clone.Id = Guid.NewGuid().ToString("N");
                    return clone;
                }))
        };
    }

    /// <summary>
    /// 选中刚创建的方案，并让列表视图定位到该方案。
    /// </summary>
    private void SelectCreatedScheme(SchemeProfile scheme)
    {
        SearchText = string.Empty;
        SchemesView.Refresh();
        SelectedScheme = scheme;
        SchemesView.MoveCurrentTo(scheme);
    }

    /// <summary>
    /// 限制新增和复制命令的触发频率，避免连续点击重复创建。
    /// </summary>
    private bool CanRunCreateOrCopyCommand()
    {
        DateTime now = DateTime.UtcNow;
        if (now - _lastCreateOrCopyCommandAt < TimeSpan.FromMilliseconds(300))
        {
            return false;
        }

        _lastCreateOrCopyCommandAt = now;
        return true;
    }

    /// <summary>
    /// 根据前缀生成当前方案列表内唯一的方案名称。
    /// </summary>
    private string GenerateUniqueSchemeName(string prefix)
    {
        HashSet<string> existingNames = new(Schemes.Select(scheme => scheme.SchemeName), StringComparer.OrdinalIgnoreCase);
        int index = existingNames.Count + 1;
        string candidate;

        do
        {
            candidate = $"{prefix} {index}";
            index++;
        }
        while (existingNames.Contains(candidate));

        return candidate;
    }

    /// <summary>
    /// 根据原方案名称生成当前列表内唯一的复制方案名称。
    /// </summary>
    private string GenerateCopySchemeName(string baseName)
    {
        HashSet<string> existingNames = new(Schemes.Select(scheme => scheme.SchemeName), StringComparer.OrdinalIgnoreCase);
        string normalizedName = string.IsNullOrWhiteSpace(baseName) ? "方案" : baseName.Trim();
        string copyName = $"{normalizedName} 副本";
        if (!existingNames.Contains(copyName))
        {
            return copyName;
        }

        for (int index = 2; ; index++)
        {
            string candidate = $"{copyName} {index}";
            if (!existingNames.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// 根据前缀生成目标方案内唯一的方案业务名称。
    /// </summary>
    private string GenerateUniqueSchemeStepName(string prefix, SchemeProfile? targetScheme = null)
    {
        SchemeProfile? scheme = targetScheme ?? SelectedScheme;
        HashSet<string> existingNames = new(
            scheme?.Steps.Select(step => step.DisplayName) ?? Enumerable.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        string baseName = string.IsNullOrWhiteSpace(prefix) ? "业务" : prefix.Trim();
        string candidate = baseName;
        int index = 1;

        while (existingNames.Contains(candidate))
        {
            index++;
            candidate = $"{baseName} {index}";
        }

        return candidate;
    }

    #endregion

    #region 页面状态与命令刷新

    private void Schemes_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RaisePageSummaryChanged();
        SchemesView.Refresh();
        RaiseCommandStatesChanged();
    }

    private void SetPageStatus(string text, Brush brush)
    {
        PageStatusText = text;
        PageStatusBrush = brush;
    }

    private void RaiseCommandStatesChanged()
    {
        RaiseCommandState(DuplicateSchemeCommand);
        RaiseCommandState(DeleteSchemeCommand);
        RaiseCommandState(ExportSchemeCommand);
        RaiseCommandState(AddBusinessStepToSchemeCommand);
        RaiseCommandState(RemoveBusinessStepFromSchemeCommand);
    }

    private static void RaiseCommandState(ICommand? command)
    {
        if (command is RelayCommand relayCommand)
        {
            relayCommand.RaiseCanExecuteChanged();
        }
    }

    #endregion

}



