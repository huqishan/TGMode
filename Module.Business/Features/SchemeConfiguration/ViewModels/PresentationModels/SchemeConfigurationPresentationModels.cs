using ControlLibrary;
using System.Windows.Media;
using Module.Business.Features.OperationEditing.ViewModels.PresentationModels;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Module.Business.Features.SchemeConfiguration.ViewModels.PresentationModels
{
    /// <summary>
    /// 方案业务抽屉中的业务参数展示行。
    /// </summary>
    public sealed class SchemeBusinessStepParameterItem : ViewModelBase
    {
        #region Properties

        #region 参数名称

        /// <summary>参数或界面显示名称。</summary>
        private string _name = string.Empty;

        /// <summary>参数或界面显示名称。</summary>
        public string Name { get => _name; set => SetField(ref _name, value ?? string.Empty, true); }

        #endregion

        #region 参数取值

        /// <summary>参数对应的值或来源字段。</summary>
        private string _value = string.Empty;

        /// <summary>参数对应的值或来源字段。</summary>
        public string Value { get => _value; set => SetField(ref _value, value ?? string.Empty, true); }

        #endregion

        #region 参数单位

        /// <summary>参数单位。</summary>
        private string _unit = string.Empty;

        /// <summary>参数单位。</summary>
        public string Unit { get => _unit; set => SetField(ref _unit, value ?? string.Empty, true); }

        #endregion

        #region 判断符号

        /// <summary>返回参数判断符号。</summary>
        private string _operator = "NA";

        /// <summary>返回参数判断符号。</summary>
        public string Operator { get => _operator; set => SetField(ref _operator, value ?? "=", true); }

        #endregion

        #region 判断值

        /// <summary>返回参数判断值。</summary>
        private string _judgeValue = string.Empty;

        /// <summary>返回参数判断值。</summary>
        public string JudgeValue { get => _judgeValue; set => SetField(ref _judgeValue, value ?? string.Empty, true); }

        #endregion

        #region 是否继续使用

        /// <summary>方案执行时是否继续使用该参数；切换内置业务后遗留参数默认为不使用。</summary>
        private bool _isUsed = true;

        /// <summary>方案执行时是否继续使用该参数；切换内置业务后遗留参数默认为不使用。</summary>
        public bool IsUsed { get => _isUsed; set => SetField(ref _isUsed, value, true); }

        #endregion

        #endregion

        /// <summary>创建参数配置副本。</summary>
        public SchemeBusinessStepParameterItem Clone() => new()
        {
            Name = Name,
            Value = Value,
            Unit = Unit,
            Operator = Operator,
            JudgeValue = JudgeValue,
            IsUsed = IsUsed
        };
    }

    /// <summary>
    /// 判断条件表格参数行，统一承载输入参数和返回参数。
    /// 编辑过程使用独立字段，只有点击保存后才回写方案业务。
    /// </summary>
    public sealed class SchemeConditionEditorItem : ViewModelBase
    {
        #region 构造函数

        /// <summary>按业务参数行初始化编辑行，输入参数与返回参数的取值字段互为镜像。</summary>
        /// <param name="parameter">源业务参数行。</param>
        /// <param name="isInputParameter">是否为输入参数行。</param>
        public SchemeConditionEditorItem(
            SchemeBusinessStepParameterItem parameter,
            bool isInputParameter)
        {
            ArgumentNullException.ThrowIfNull(parameter);
            IsInputParameter = isInputParameter;
            ParameterName = isInputParameter ? parameter.Name : parameter.Value;
            _unit = isInputParameter ? string.Empty : parameter.Unit;
            _editableValue = isInputParameter ? parameter.Value : parameter.Name;
            _operator = parameter.Operator;
            _judgeValue = parameter.JudgeValue;
        }

        #endregion

        #region Properties

        #region 参数单位

        /// <summary>参数单位，输入参数行恒为空。</summary>
        private string _unit = string.Empty;

        /// <summary>参数单位。</summary>
        public string Unit
        {
            get => _unit;
            set => SetField(ref _unit, value ?? string.Empty, true);
        }

        #endregion

        #region 可编辑取值

        /// <summary>编辑中的取值，保存前不回写方案业务。</summary>
        private string _editableValue = string.Empty;

        /// <summary>可编辑取值。</summary>
        public string EditableValue
        {
            get => _editableValue;
            set => SetField(ref _editableValue, value ?? string.Empty, true);
        }

        #endregion

        #region 判断符号

        /// <summary>返回参数判断符号。</summary>
        private string _operator = "NA";

        /// <summary>返回参数判断符号。</summary>
        public string Operator
        {
            get => _operator;
            set => SetField(ref _operator, value ?? "NA", true);
        }

        #endregion

        #region 判断值

        /// <summary>返回参数判断值。</summary>
        private string _judgeValue = string.Empty;

        /// <summary>返回参数判断值。</summary>
        public string JudgeValue
        {
            get => _judgeValue;
            set => SetField(ref _judgeValue, value ?? string.Empty, true);
        }

        #endregion

        #endregion

        /// <summary>是否为输入参数行。</summary>
        public bool IsInputParameter { get; }

        /// <summary>是否为返回参数行。</summary>
        public bool IsReturnParameter => !IsInputParameter;

        /// <summary>参数类型展示文案（输入参数/返回参数）。</summary>
        public string ParameterType => IsInputParameter ? "输入参数" : "返回参数";

        /// <summary>参数名称，来自源业务参数行。</summary>
        public string ParameterName { get; }
    }

    /// <summary>
    /// 判断条件表格中的业务分组，业务信息作为纵向合并单元格显示。
    /// </summary>
    public sealed class SchemeConditionBusinessGroup
    {
        public SchemeConditionBusinessGroup(SchemeBusinessStepItem source, IEnumerable<SchemeConditionEditorItem> items)
        {
            Source = source ?? throw new ArgumentNullException(nameof(source));
            Items = new ObservableCollection<SchemeConditionEditorItem>(items ?? Enumerable.Empty<SchemeConditionEditorItem>());
        }

        internal SchemeBusinessStepItem Source { get; }

        public string DisplayTitle => $"{Source.Num:00} {Source.DisplayName}";

        public string ParameterSummary =>
            $"输入 {Items.Count(item => item.IsInputParameter)} · 返回 {Items.Count(item => item.IsReturnParameter)}";

        public ObservableCollection<SchemeConditionEditorItem> Items { get; }
    }

    /// <summary>
    /// 业务方案，承载工作流程和执行顺序的顶层容器
    /// </summary>
    public sealed class SchemeProfile : ViewModelBase
    {
        #region 构造函数

        /// <summary>构造函数，默认挂接业务步骤集合的变更监听。</summary>
        public SchemeProfile()
        {
            AttachSteps(_steps);
        }

        #endregion

        #region Properties

        #region 方案唯一标识

        /// <summary>方案唯一标识，新建时自动生成。</summary>
        private string _id = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 方案唯一标识
        /// </summary>
        public string Id
        {
            get => _id;
            set => SetField(ref _id, string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim());
        }

        #endregion

        #region 方案名称

        /// <summary>方案名称。</summary>
        private string _schemeName = "方案 1";

        /// <summary>
        /// 方案名称
        /// </summary>
        public string SchemeName
        {
            get => _schemeName;
            set
            {
                if (SetField(ref _schemeName, value ?? string.Empty, true))
                {
                    MarkModified();
                }
            }
        }

        #endregion

        #region 最后修改时间

        /// <summary>最后修改时间。</summary>
        private DateTime _lastModifiedAt = DateTime.Now;

        /// <summary>
        /// 最后修改时间
        /// </summary>
        public DateTime LastModifiedAt
        {
            get => _lastModifiedAt;
            set
            {
                DateTime normalizedValue = value == default ? DateTime.Now : value;
                if (SetField(ref _lastModifiedAt, normalizedValue))
                {
                    OnPropertyChanged(nameof(LastModifiedText));
                }
            }
        }

        #endregion

        #region 业务项集合

        /// <summary>业务项集合，替换时重新挂接变更监听。</summary>
        private ObservableCollection<SchemeBusinessStepItem> _steps = new();

        /// <summary>
        /// 业务项集合
        /// </summary>
        public ObservableCollection<SchemeBusinessStepItem> Steps
        {
            get => _steps;
            set
            {
                if (ReferenceEquals(_steps, value))
                {
                    return;
                }

                DetachSteps(_steps);
                _steps = value ?? new ObservableCollection<SchemeBusinessStepItem>();
                AttachSteps(_steps);
                OnPropertyChanged();
                OnPropertyChanged(nameof(StepCount));
                MarkModified();
            }
        }

        #endregion

        #region 修改标记

        /// <summary>当前方案内容是否存在尚未保存的修改。</summary>
        private bool _isModified;

        /// <summary>
        /// 当前方案内容是否存在尚未保存的修改；该状态仅用于页面保存流程，不写入配置文件。
        /// </summary>
        [JsonIgnore]
        public bool IsModified => _isModified;

        #endregion

        #endregion

        /// <summary>业务步骤数量，仅用于界面展示，不参与序列化。</summary>
        [JsonIgnore]
        public int StepCount => Steps.Count;

        /// <summary>最后修改时间展示文案。</summary>
        [JsonIgnore]
        public string LastModifiedText => $"最后修改：{LastModifiedAt:yyyy-MM-dd HH:mm:ss}";

        #region 集合通知

        private void AttachSteps(ObservableCollection<SchemeBusinessStepItem> steps)
        {
            steps.CollectionChanged += Steps_CollectionChanged;
            foreach (SchemeBusinessStepItem step in steps)
            {
                step.PropertyChanged += Step_PropertyChanged;
            }

        }

        private void DetachSteps(ObservableCollection<SchemeBusinessStepItem> steps)
        {
            steps.CollectionChanged -= Steps_CollectionChanged;
            foreach (SchemeBusinessStepItem step in steps)
            {
                step.PropertyChanged -= Step_PropertyChanged;
            }
        }

        private void Steps_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Move)
            {
                OnPropertyChanged(nameof(Steps));
                MarkModified();
                return;
            }

            if (e.NewItems is not null)
            {
                foreach (SchemeBusinessStepItem step in e.NewItems.OfType<SchemeBusinessStepItem>())
                {
                    step.PropertyChanged += Step_PropertyChanged;
                }
            }

            if (e.OldItems is not null)
            {
                foreach (SchemeBusinessStepItem step in e.OldItems.OfType<SchemeBusinessStepItem>())
                {
                    step.PropertyChanged -= Step_PropertyChanged;
                }
            }

            OnPropertyChanged(nameof(Steps));
            OnPropertyChanged(nameof(StepCount));
            MarkModified();
        }

        private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(SchemeBusinessStepItem.DisplayName)
                or nameof(SchemeBusinessStepItem.IsStartupEnabled)
                or nameof(SchemeBusinessStepItem.IsReTestEnabled)
                or nameof(SchemeBusinessStepItem.ReTestCount)
                or nameof(SchemeBusinessStepItem.IsConfirmReTest))
            {
                OnPropertyChanged(nameof(Steps));
                MarkModified();
            }
        }

        #endregion

        #region 克隆

        public SchemeProfile Clone()
        {
            SchemeProfile clone = new()
            {
                Id = Id,
                SchemeName = SchemeName,
                LastModifiedAt = LastModifiedAt,
                Steps = new ObservableCollection<SchemeBusinessStepItem>(Steps.Select(step => step.Clone()))
            };

            if (!IsModified)
            {
                clone.AcceptChanges();
            }

            return clone;
        }

        #endregion

        #region 修改时间戳

        /// <summary>
        /// 标记方案存在尚未保存的修改。最后修改时间只在配置成功保存时更新。
        /// </summary>
        public void MarkModified()
        {
            if (_isModified)
            {
                return;
            }

            _isModified = true;
            OnPropertyChanged(nameof(IsModified));
        }

        /// <summary>
        /// 使用本次成功保存的时间提交修改，并清除未保存标记。
        /// </summary>
        public void AcceptChanges(DateTime savedAt)
        {
            LastModifiedAt = savedAt;
            AcceptChanges();
        }

        /// <summary>
        /// 保留当前最后修改时间，仅清除加载、克隆或保存后的临时修改标记。
        /// </summary>
        public void AcceptChanges()
        {
            if (!_isModified)
            {
                return;
            }

            _isModified = false;
            OnPropertyChanged(nameof(IsModified));
        }

        #endregion
    }

    /// <summary>
    /// 方案中的业务步骤项：引用一个已配置业务，并承载启用、重测等执行配置。
    /// </summary>
    public sealed class SchemeBusinessStepItem : ViewModelBase
    {
        #region Properties

        #region 业务唯一标识

        /// <summary>业务步骤唯一标识，新建时自动生成。</summary>
        private string _id = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 业务唯一标识
        /// </summary>
        public string Id
        {
            get => _id;
            set => SetField(ref _id, string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim());
        }

        #endregion

        #region 序号

        /// <summary>业务步骤序号，最小为 1。</summary>
        private int _num = 1;

        /// <summary>
        /// 序号
        /// </summary>
        public int Num
        {
            get => _num;
            set => SetField(ref _num, Math.Max(1, value));
        }

        #endregion

        #region 显示名称

        /// <summary>业务步骤显示名称（用户自定义标签）。</summary>
        private string _displayName = string.Empty;

        /// <summary>
        /// 业务步骤显示名称（用户自定义标签，用于日志与界面展示，不参与执行定位）。
        /// </summary>
        public string DisplayName
        {
            get => _displayName;
            set => SetField(ref _displayName, value ?? string.Empty, true);
        }

        #endregion

        #region 引用业务名称

        /// <summary>所引用业务的名称（执行键）。</summary>
        private string _businessName = "初始化";

        /// <summary>
        /// 所引用业务的名称（执行键，按此名称加载业务配置执行）。
        /// </summary>
        public string BusinessName
        {
            get => _businessName;
            set => SetField(ref _businessName, value ?? string.Empty, true);
        }

        #endregion

        #region 勾选状态

        /// <summary>界面批量操作勾选状态，不参与配置序列化。</summary>
        private bool _isChecked;

        /// <summary>
        /// 界面批量操作勾选状态，不参与配置序列化。
        /// </summary>
        [JsonIgnore]
        public bool IsChecked
        {
            get => _isChecked;
            set => SetField(ref _isChecked, value);
        }

        #endregion

        #region 是否启用

        /// <summary>是否启用该业务步骤。</summary>
        private bool _isStartupEnabled = true;

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsStartupEnabled
        {
            get => _isStartupEnabled;
            set => SetField(ref _isStartupEnabled, value);
        }

        #endregion

        #region 是否NG重测

        /// <summary>是否NG重测。</summary>
        private bool _isReTestEnabled;

        /// <summary>
        /// 是否NG重测
        /// </summary>
        public bool IsReTestEnabled
        {
            get => _isReTestEnabled;
            set => SetField(ref _isReTestEnabled, value);
        }

        #endregion

        #region 重测次数

        /// <summary>重测次数，最小为 1。</summary>
        private int _reTestCount = 1;

        /// <summary>
        /// 重测次数
        /// </summary>
        public int ReTestCount
        {
            get => _reTestCount;
            set => SetField(ref _reTestCount, Math.Max(1, value));
        }

        #endregion

        #region 弹框确认重测

        /// <summary>是否需要弹框确认重测。</summary>
        private bool _isConfirmReTest;

        /// <summary>
        /// 弹框确认是否重测
        /// </summary>
        public bool IsConfirmReTest
        {
            get => _isConfirmReTest;
            set => SetField(ref _isConfirmReTest, value);
        }

        #endregion

        #region 输入参数集合

        /// <summary>方案业务实例的可编辑输入参数。</summary>
        private ObservableCollection<SchemeBusinessStepParameterItem> _inputParameters = new();

        /// <summary>方案业务实例的可编辑输入参数。</summary>
        public ObservableCollection<SchemeBusinessStepParameterItem> InputParameters
        {
            get => _inputParameters;
            set => SetField(ref _inputParameters, value ?? new ObservableCollection<SchemeBusinessStepParameterItem>());
        }

        #endregion

        #region 返回参数集合

        /// <summary>方案业务实例的可编辑显示返回参数。</summary>
        private ObservableCollection<SchemeBusinessStepParameterItem> _returnParameters = new();

        /// <summary>方案业务实例的可编辑显示返回参数。</summary>
        public ObservableCollection<SchemeBusinessStepParameterItem> ReturnParameters
        {
            get => _returnParameters;
            set => SetField(ref _returnParameters, value ?? new ObservableCollection<SchemeBusinessStepParameterItem>());
        }

        #endregion

        #endregion

        #region 克隆

        public SchemeBusinessStepItem Clone()
        {
            return new SchemeBusinessStepItem
            {
                Id = Id,
                Num = Num,
                DisplayName = DisplayName,
                BusinessName = BusinessName,
                IsStartupEnabled = IsStartupEnabled,
                IsReTestEnabled = IsReTestEnabled,
                ReTestCount = ReTestCount,
                IsConfirmReTest = IsConfirmReTest,
                InputParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(InputParameters.Select(item => item.Clone())),
                ReturnParameters = new ObservableCollection<SchemeBusinessStepParameterItem>(ReturnParameters.Select(item => item.Clone()))
            };
        }

        #endregion
    }

/// <summary>
/// 方案配置页绑定模型：承载搜索文本、页面状态、抽屉状态与业务编辑状态等界面绑定属性。
/// </summary>
public sealed class SchemeConfigurationPresentationModel : ViewModelBase
{
    #region 搜索文本

    private string _searchText = string.Empty;

    /// <summary>方案列表搜索文本，变化时由 ViewModel 刷新过滤。</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetField(ref _searchText, value ?? string.Empty);
    }

    #endregion

    #region 批量业务筛选文本

    private string _batchBusinessStepSearchText = string.Empty;

    /// <summary>批量业务抽屉中的名称筛选文本，变化时由 ViewModel 刷新过滤。</summary>
    public string BatchBusinessStepSearchText
    {
        get => _batchBusinessStepSearchText;
        set => SetField(ref _batchBusinessStepSearchText, value ?? string.Empty);
    }

    #endregion

    #region 页面状态文本

    private string _pageStatusText = "等待编辑";

    /// <summary>页面状态文本。</summary>
    public string PageStatusText
    {
        get => _pageStatusText;
        set => SetField(ref _pageStatusText, value);
    }

    #endregion

    #region 页面状态颜色

    private Brush _pageStatusBrush = StatusBrushes.Neutral;

    /// <summary>页面状态颜色。</summary>
    public Brush PageStatusBrush
    {
        get => _pageStatusBrush;
        set => SetField(ref _pageStatusBrush, value);
    }

    #endregion

    #region 抽屉打开状态

    private bool _isBusinessStepParameterDrawerOpen;

    /// <summary>是否显示方案业务参数配置抽屉，变化时由 ViewModel 通知界面动画桥接。</summary>
    public bool IsBusinessStepParameterDrawerOpen
    {
        get => _isBusinessStepParameterDrawerOpen;
        set => SetField(ref _isBusinessStepParameterDrawerOpen, value);
    }

    private bool _isBatchBusinessStepDrawerOpen;

    /// <summary>是否显示批量业务浏览抽屉，变化时由 ViewModel 通知界面动画桥接。</summary>
    public bool IsBatchBusinessStepDrawerOpen
    {
        get => _isBatchBusinessStepDrawerOpen;
        set => SetField(ref _isBatchBusinessStepDrawerOpen, value);
    }

    #endregion

    #region 编辑中的业务副本

    private SchemeBusinessStepItem? _editingSchemeBusinessStep;

    /// <summary>抽屉中正在编辑的业务副本；保存前不会修改方案集合。</summary>
    public SchemeBusinessStepItem? EditingSchemeBusinessStep
    {
        get => _editingSchemeBusinessStep;
        set => SetField(ref _editingSchemeBusinessStep, value);
    }

    #endregion

    #region 状态颜色缓存

    private static class StatusBrushes
    {
        public static readonly Brush Neutral =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
    }

    #endregion
}
/// <summary>
/// 方案判断条件编辑器绑定模型：承载抽屉开关、搜索文本与参数筛选等界面绑定属性。
/// </summary>
public sealed class SchemeConditionEditorPresentationModel : ViewModelBase
{
    #region 抽屉打开状态

    private bool _isOpen;

    /// <summary>抽屉是否打开，变化时由 ViewModel 通知界面动画桥接。</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set => SetField(ref _isOpen, value);
    }

    #endregion

    #region 搜索文本

    private string _searchText = string.Empty;

    /// <summary>参数搜索文本，变化时由 ViewModel 刷新分组。</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetField(ref _searchText, value ?? string.Empty);
    }

    #endregion

    #region 参数类型筛选

    private string _selectedParameterFilter = "全部参数";

    /// <summary>参数类型筛选，变化时由 ViewModel 刷新分组。</summary>
    public string SelectedParameterFilter
    {
        get => _selectedParameterFilter;
        set => SetField(ref _selectedParameterFilter, value ?? "全部参数");
    }

    #endregion
}}
