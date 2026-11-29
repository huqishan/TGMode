using ControlLibrary;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace Module.Business.Features.OperationEditing.ViewModels.PresentationModels
{
    /// <summary>
    /// 业务步骤编辑实体，是方案中单个步骤在编辑器与持久化层的统一呈现模型：
    /// 操作对象与指令/方法、返回值集合名、Lua 脚本、输入参数、返回值行与条件执行都在此承载。
    /// 集合与子实体的变化会通过事件订阅上浮，供编辑器识别未保存修改。
    /// </summary>
    public sealed class WorkStepOperation : ViewModelBase
    {
        #region 构造函数

        public WorkStepOperation()
        {
            AttachParameters(_parameters);
            AttachReturnValues(_returnValues);
            _conditionExecution.PropertyChanged += ConditionExecution_PropertyChanged;
        }

        #endregion

        #region Properties

        #region 步骤唯一标识

        /// <summary>步骤唯一标识。</summary>
        private string _id = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 步骤唯一标识
        /// </summary>
        public string Id
        {
            get => _id;
            set => SetField(ref _id, string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim());
        }

        #endregion

        #region 序号

        /// <summary>步骤序号，最小为 1。</summary>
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

        #region 操作对象名称

        /// <summary>操作对象名称，默认 System 系统方法。</summary>
        private string _operationObjectName = "System";

        /// <summary>
        /// 操作对象名称（如"System"或具体设备名称）
        /// </summary>
        public string OperationObjectName
        {
            get => _operationObjectName;
            set => SetField(ref _operationObjectName, value ?? string.Empty, true);
        }

        #endregion

        #region 指令/方法名

        /// <summary>指令/方法名，变化时驱动编辑器重建参数行与返回值行。</summary>
        private string _pCommandName = string.Empty;

        /// <summary>
        /// 指令/方法名：随操作对象而异——协议指令名、业务方法 Id（含 System 方法）、嵌套业务名，Lua 步骤为 "Lua"。
        /// 该字段变化驱动编辑器重建参数行与返回值行。
        /// </summary>
        public string PCommandName
        {
            get => _pCommandName;
            set => SetField(ref _pCommandName, value ?? string.Empty, true);
        }

        #endregion

        #region 返回值集合名

        /// <summary>返回值集合名（返回值键的前缀）。</summary>
        private string _returnValue = string.Empty;

        /// <summary>
        /// 返回值集合名（返回值键的前缀），与返回值键组成“集合名_返回值键”供后续步骤按名引用。
        /// </summary>
        public string ReturnValue
        {
            get => _returnValue;
            set => SetField(ref _returnValue, value ?? string.Empty, true);
        }

        #endregion

        #region Lua脚本内容

        /// <summary>Lua 脚本内容。</summary>
        private string _luaScript = string.Empty;

        /// <summary>
        /// Lua 脚本内容
        /// </summary>
        public string LuaScript
        {
            get => _luaScript;
            set => SetField(ref _luaScript, value ?? string.Empty);
        }

        #endregion

        #region 步骤摘要

        /// <summary>步骤摘要。</summary>
        private string _summary = string.Empty;

        /// <summary>
        /// 步骤摘要，用于配置界面展示、搜索以及执行过程记录。
        /// </summary>
        public string Summary
        {
            get => _summary;
            set => SetField(ref _summary, value ?? string.Empty, true);
        }

        #endregion

        #region 延时时间

        /// <summary>延时时间（毫秒），最小为 0。</summary>
        private int _delayMilliseconds;

        /// <summary>
        /// 延时时间
        /// </summary>
        public int DelayMilliseconds
        {
            get => _delayMilliseconds;
            set => SetField(ref _delayMilliseconds, Math.Max(0, value));
        }

        #endregion

        #region 是否修改了参数

        /// <summary>是否修改了参数。</summary>
        private bool _isEditParameter;

        /// <summary>
        /// 是否修改了参数
        /// </summary>
        public bool IsEditParameter
        {
            get => _isEditParameter;
            set => SetField(ref _isEditParameter, value);
        }

        #endregion

        #region 是否选中

        /// <summary>是否选中，仅服务于界面批量操作，不参与序列化。</summary>
        private bool _isChecked;

        /// <summary>
        /// 是否选中
        /// </summary>
        [JsonIgnore]
        public bool IsChecked
        {
            get => _isChecked;
            set => SetField(ref _isChecked, value);
        }

        #endregion

        #region 输入参数集合

        /// <summary>输入参数集合，随集合与子项变化上浮事件。</summary>
        private ObservableCollection<InputParameter> _parameters = new();

        /// <summary>
        /// 输入参数集合
        /// </summary>
        public ObservableCollection<InputParameter> Parameters
        {
            get => _parameters;
            set
            {
                if (ReferenceEquals(_parameters, value))
                {
                    return;
                }

                DetachParameters(_parameters);
                _parameters = value ?? new ObservableCollection<InputParameter>();
                AttachParameters(_parameters);
                OnPropertyChanged();
            }
        }

        #endregion

        #region 返回值集合

        /// <summary>返回值集合，随集合与子项变化上浮事件。</summary>
        private ObservableCollection<ReturnValue> _returnValues = new();

        /// <summary>
        /// 返回值集合
        /// </summary>
        public ObservableCollection<ReturnValue> ReturnValues
        {
            get => _returnValues;
            set
            {
                if (ReferenceEquals(_returnValues, value))
                {
                    return;
                }

                DetachReturnValues(_returnValues);
                _returnValues = value ?? new ObservableCollection<ReturnValue>();
                AttachReturnValues(_returnValues);
                OnPropertyChanged();
            }
        }

        #endregion

        #region 条件执行配置

        /// <summary>条件执行配置，变化时重新订阅子实体事件。</summary>
        private ConditionExecution _conditionExecution = new();

        /// <summary>
        /// 条件执行配置。该实体跟随步骤一起克隆和保存，未启用时执行器可直接忽略其余字段。
        /// </summary>
        public ConditionExecution ConditionExecution
        {
            get => _conditionExecution;
            set
            {
                ConditionExecution normalized = value ?? new ConditionExecution();
                if (ReferenceEquals(_conditionExecution, normalized))
                {
                    return;
                }

                _conditionExecution.PropertyChanged -= ConditionExecution_PropertyChanged;
                _conditionExecution = normalized;
                _conditionExecution.PropertyChanged += ConditionExecution_PropertyChanged;
                OnPropertyChanged();
            }
        }

        #endregion

        #endregion

        #region 集合通知

        /// <summary>订阅参数集合与集合内各参数项的变化。</summary>
        private void AttachParameters(ObservableCollection<InputParameter> parameters)
        {
            parameters.CollectionChanged += Parameters_CollectionChanged;
            foreach (InputParameter parameter in parameters)
            {
                parameter.PropertyChanged += Parameter_PropertyChanged;
            }
        }

        /// <summary>解除参数集合与各参数项的变化订阅。</summary>
        private void DetachParameters(ObservableCollection<InputParameter> parameters)
        {
            parameters.CollectionChanged -= Parameters_CollectionChanged;
            foreach (InputParameter parameter in parameters)
            {
                parameter.PropertyChanged -= Parameter_PropertyChanged;
            }
        }

        private void Parameters_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems is not null)
            {
                foreach (InputParameter parameter in e.NewItems.OfType<InputParameter>())
                {
                    parameter.PropertyChanged += Parameter_PropertyChanged;
                }
            }

            if (e.OldItems is not null)
            {
                foreach (InputParameter parameter in e.OldItems.OfType<InputParameter>())
                {
                    parameter.PropertyChanged -= Parameter_PropertyChanged;
                }
            }
        }

        /// <summary>响应参数项字段变化，保留键名清单用于后续“未保存修改”识别扩展。</summary>
        private void Parameter_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(InputParameter.ParameterName)
                or nameof(InputParameter.ParameterType)
                or nameof(InputParameter.Value)
                or nameof(InputParameter.Description))
            {
            }
        }

        /// <summary>订阅返回值集合与集合内各返回值行的变化。</summary>
        private void AttachReturnValues(ObservableCollection<ReturnValue> returnValues)
        {
            returnValues.CollectionChanged += ReturnValues_CollectionChanged;
            foreach (ReturnValue returnValue in returnValues)
            {
                returnValue.PropertyChanged += ReturnValue_PropertyChanged;
            }
        }

        /// <summary>解除返回值集合与各返回值行的变化订阅。</summary>
        private void DetachReturnValues(ObservableCollection<ReturnValue> returnValues)
        {
            returnValues.CollectionChanged -= ReturnValues_CollectionChanged;
            foreach (ReturnValue returnValue in returnValues)
            {
                returnValue.PropertyChanged -= ReturnValue_PropertyChanged;
            }
        }

        private void ReturnValues_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems is not null)
            {
                foreach (ReturnValue returnValue in e.NewItems.OfType<ReturnValue>())
                {
                    returnValue.PropertyChanged += ReturnValue_PropertyChanged;
                }
            }

            if (e.OldItems is not null)
            {
                foreach (ReturnValue returnValue in e.OldItems.OfType<ReturnValue>())
                {
                    returnValue.PropertyChanged -= ReturnValue_PropertyChanged;
                }
            }
        }

        /// <summary>响应返回值行字段变化，保留键名清单用于后续“未保存修改”识别扩展。</summary>
        private void ReturnValue_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(global::Module.Business.Features.OperationEditing.ViewModels.PresentationModels.ReturnValue.ReturnParameterName)
                or nameof(global::Module.Business.Features.OperationEditing.ViewModels.PresentationModels.ReturnValue.IsShowView)
                or nameof(global::Module.Business.Features.OperationEditing.ViewModels.PresentationModels.ReturnValue.ViewDataName)
                or nameof(global::Module.Business.Features.OperationEditing.ViewModels.PresentationModels.ReturnValue.Unit))
            {
            }
        }

        /// <summary>
        /// 将条件子实体的字段变化提升为步骤实体变化，保证业务页面能够识别未保存修改。
        /// </summary>
        private void ConditionExecution_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(ConditionExecution));
        }

        #endregion

        #region 克隆

        /// <summary>创建步骤的深拷贝副本；选中态不复刻，副本供编辑器独立编辑。</summary>
        public WorkStepOperation Clone()
        {
            return new WorkStepOperation
            {
                Id = Id,
                Num = Num,
                OperationObjectName = OperationObjectName,
                PCommandName = PCommandName,
                ReturnValue = ReturnValue,
                LuaScript = LuaScript,
                Summary = Summary,
                DelayMilliseconds = DelayMilliseconds,
                IsEditParameter = IsEditParameter,
                IsChecked = false,
                Parameters = new ObservableCollection<InputParameter>(Parameters.Select(parameter => parameter.Clone())),
                ReturnValues = new ObservableCollection<ReturnValue>(ReturnValues.Select(returnValue => returnValue.Clone())),
                ConditionExecution = ConditionExecution.Clone()
            };
        }

        #endregion

    }

    /// <summary>
    /// 步骤条件执行视图实体，保存条件两侧参数、关系符及判断失败后的跳转配置。
    /// </summary>
    public sealed class ConditionExecution : ViewModelBase
    {
        #region Properties

        #region 是否启用条件执行

        /// <summary>是否启用条件执行。</summary>
        private bool _isEnabled = false;

        /// <summary>是否启用条件执行；未启用时执行器跳过条件求值。</summary>
        public bool IsEnabled { get => _isEnabled; set => SetField(ref _isEnabled, value); }

        #endregion

        #region 条件左侧参数类型

        /// <summary>条件左侧参数的取值类型。</summary>
        private string _leftParameterType = "设置值";

        /// <summary>条件左侧参数的取值类型（设置值/返回值/业务值等）。</summary>
        public string LeftParameterType { get => _leftParameterType; set => SetField(ref _leftParameterType, value ?? string.Empty, true); }

        #endregion

        #region 条件左侧取值

        /// <summary>条件左侧取值。</summary>
        private string _leftValue = string.Empty;

        /// <summary>条件左侧取值：按左侧类型解释（设置值时为字面值，返回值/业务值时为数据键名）。</summary>
        public string LeftValue { get => _leftValue; set => SetField(ref _leftValue, value ?? string.Empty); }

        #endregion

        #region 关系符

        /// <summary>关系符。</summary>
        private string _relationOperator = "NA";

        /// <summary>关系符（如 =、>、<、!= 等），决定左右值的比较方式。</summary>
        public string RelationOperator { get => _relationOperator; set => SetField(ref _relationOperator, value ?? string.Empty, true); }

        #endregion

        #region 条件右侧参数类型

        /// <summary>条件右侧参数的取值类型。</summary>
        private string _rightParameterType = "设置值";

        /// <summary>条件右侧参数的取值类型。</summary>
        public string RightParameterType { get => _rightParameterType; set => SetField(ref _rightParameterType, value ?? string.Empty, true); }

        #endregion

        #region 条件右侧取值

        /// <summary>条件右侧取值。</summary>
        private string _rightValue = string.Empty;

        /// <summary>条件右侧取值，解释规则与左侧一致。</summary>
        public string RightValue { get => _rightValue; set => SetField(ref _rightValue, value ?? string.Empty); }

        #endregion

        #region 是否启用NG跳转

        /// <summary>判断 NG 时是否启用跳转到指定步骤。</summary>
        private bool _isNgJumpEnabled;

        /// <summary>判断 NG 时是否启用跳转到指定步骤。</summary>
        public bool IsNgJumpEnabled { get => _isNgJumpEnabled; set => SetField(ref _isNgJumpEnabled, value); }

        #endregion

        #region NG跳转目标步骤

        /// <summary>判断 NG 跳转的目标步骤 Id。</summary>
        private string _ngJumpStepId = string.Empty;

        /// <summary>判断 NG 跳转的目标步骤 Id；目标不存在时执行器按失败终止。</summary>
        public string NgJumpStepId { get => _ngJumpStepId; set => SetField(ref _ngJumpStepId, value ?? string.Empty, true); }

        #endregion

        #endregion

        #region 克隆

        /// <summary>创建条件执行配置的深拷贝副本。</summary>
        public ConditionExecution Clone()
        {
            return new ConditionExecution
            {
                IsEnabled = IsEnabled,
                LeftParameterType = LeftParameterType,
                LeftValue = LeftValue,
                RelationOperator = RelationOperator,
                RightParameterType = RightParameterType,
                RightValue = RightValue,
                IsNgJumpEnabled = IsNgJumpEnabled,
                NgJumpStepId = NgJumpStepId
            };
        }

        #endregion
    }

    /// <summary>
    /// 步骤输入参数实体：参数名按类型从上下文取值（设置值字面量、返回值键、业务值键），
    /// 执行时由执行器写入业务数据字典。
    /// </summary>
    public sealed class InputParameter : ViewModelBase
    {
        #region Properties

        #region 步骤唯一标识

        /// <summary>步骤唯一标识。</summary>
        private string _id = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 步骤唯一标识
        /// </summary>
        public string Id
        {
            get => _id;
            set => SetField(ref _id, string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim());
        }

        #endregion

        #region 序号

        /// <summary>步骤序号，最小为 1。</summary>
        private int _num = 1;

        /// <summary>
        /// 序号
        /// </summary>
        public int Num
        {
            get => _num;
            set
            {
                SetField(ref _num, Math.Max(1, value));
            }
        }

        #endregion

        #region 参数名称

        /// <summary>参数名称。</summary>
        private string _parameterName = string.Empty;

        /// <summary>
        /// 参数名称
        /// </summary>
        public string ParameterName
        {
            get => _parameterName;
            set => SetField(ref _parameterName, value ?? string.Empty, true);
        }

        #endregion

        #region 参数类型

        /// <summary>参数类型。</summary>
        private string _parameterType = "设置值";

        /// <summary>
        /// 参数类型（设置值/返回值/全局值）
        /// </summary>
        public string ParameterType
        {
            get => _parameterType;
            set => SetField(ref _parameterType, value ?? string.Empty, true);
        }

        #endregion

        #region 参数取值

        /// <summary>参数取值。</summary>
        private string _value = string.Empty;

        /// <summary>
        /// 设置值字面量，或返回值/业务值类型下的数据键名（如“集合名_返回值键”）。
        /// </summary>
        public string Value
        {
            get => _value;
            set => SetField(ref _value, value ?? string.Empty, true);
        }

        #endregion

        #region 参数说明

        /// <summary>参数说明。</summary>
        private string _description = string.Empty;

        /// <summary>参数说明，展示在编辑器参数表格中。</summary>
        public string Description
        {
            get => _description;
            set => SetField(ref _description, value ?? string.Empty, true);
        }

        #endregion

        #endregion

        #region 克隆

        /// <summary>创建输入参数的深拷贝副本。</summary>
        public InputParameter Clone()
        {
            return new InputParameter
            {
                Id = Id,
                Num = Num,
                ParameterName = ParameterName,
                ParameterType = ParameterType,
                Value = Value,
                Description = Description
            };
        }

        #endregion
    }

    /// <summary>
    /// 输入参数编辑行，仅包装持久化业务参数供 DataGrid 绑定。
    /// </summary>
    public sealed class InputParameterEditorItem
    {
        #region 构造函数

        /// <summary>创建编辑行，包装指定的业务输入参数。</summary>
        /// <param name="parameter">被包装的业务输入参数，不允许为空。</param>
        public InputParameterEditorItem(InputParameter parameter)
        {
            Parameter = parameter ?? throw new ArgumentNullException(nameof(parameter));
        }

        #endregion

        /// <summary>
        /// 当前编辑行对应的业务输入参数。
        /// </summary>
        public InputParameter Parameter { get; }
    }

    /// <summary>
    /// 步骤返回值行实体：“返回值键”与步骤的返回值集合名组成后续步骤引用的完整键，
    /// 并可勾选“显示”将该返回值推送至界面；键名由编辑器按来源（特性声明/脚本提取/镜像行）自动生成。
    /// </summary>
    public sealed class ReturnValue : ViewModelBase
    {
        #region Properties

        #region 步骤唯一标识

        /// <summary>步骤唯一标识。</summary>
        private string _id = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 步骤唯一标识
        /// </summary>
        public string Id
        {
            get => _id;
            set => SetField(ref _id, string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value.Trim());
        }

        #endregion

        #region 序号

        /// <summary>返回值行序号，最小为 1。</summary>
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

        #region 返回值键

        /// <summary>返回值键，变化时联动刷新显示名称。</summary>
        private string _returnParameterName = string.Empty;

        /// <summary>
        /// 返回值键：业务方法写入的数据键（对应 BusinessReturn 特性声明、Lua 返回表键或嵌套内层键），
        /// 与步骤的返回值集合名共同组成后续步骤引用的“集合名_返回值键”。
        /// </summary>
        public string ReturnParameterName
        {
            get => _returnParameterName;
            set
            {
                if (SetField(ref _returnParameterName, value ?? string.Empty, true))
                {
                    OnPropertyChanged(nameof(ViewDataName));
                }
            }
        }

        #endregion

        #region 是否显示到界面

        /// <summary>是否显示到界面。</summary>
        private bool _isShowView;

        /// <summary>
        /// 是否显示到界面；勾选后执行器按返回值键取实际值推送视图层。
        /// </summary>
        public bool IsShowView
        {
            get => _isShowView;
            set => SetField(ref _isShowView, value);
        }

        #endregion

        #region 显示数据名称

        /// <summary>显示到界面的数据名称；未单独设置时回退使用返回值键。</summary>
        private string _viewDataName = string.Empty;

        /// <summary>
        /// 显示到界面的数据名称；未单独设置时使用返回值参数名称。
        /// </summary>
        public string ViewDataName
        {
            get => string.IsNullOrWhiteSpace(_viewDataName) ? _returnParameterName : _viewDataName;
            set => SetField(ref _viewDataName, value ?? string.Empty, true);
        }

        #endregion

        #region 返回值单位

        /// <summary>返回值单位。</summary>
        private string _unit = string.Empty;

        /// <summary>
        /// 返回值单位。
        /// </summary>
        public string Unit
        {
            get => _unit;
            set => SetField(ref _unit, value ?? string.Empty, true);
        }

        #endregion

        #endregion

        #region 克隆

        /// <summary>创建返回值行的深拷贝副本。</summary>
        public ReturnValue Clone()
        {
            return new ReturnValue
            {
                Id = Id,
                Num = Num,
                ReturnParameterName = ReturnParameterName,
                IsShowView = IsShowView,
                ViewDataName = ViewDataName,
                Unit = Unit
            };
        }

        #endregion
    }

/// <summary>
/// 步骤编辑抽屉绑定模型：承载抽屉开关等界面绑定属性。
/// </summary>
public sealed class OperationEditorPresentationModel : ViewModelBase
{
    #region 抽屉打开状态

    private bool _isOpen;

    /// <summary>抽屉是否展开，变化时由 ViewModel 通知界面动画桥接与标题刷新。</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set => SetField(ref _isOpen, value);
    }

    #endregion
}}
