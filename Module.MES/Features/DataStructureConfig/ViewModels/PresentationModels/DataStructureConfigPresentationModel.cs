using ControlLibrary;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Module.MES.Features.DataStructureConfig.ViewModels.PresentationModels;

public enum DataStructureFieldDropMode
{
    AsRoot,
    Before,
    After,
    AsChild
}

#region 数据结构配置模型

/// <summary>
/// 单个数据结构配置，供列表和编辑区绑定。
/// </summary>
public sealed class DataStructureProfile : ViewModelBase
{
    #region 构造方法

    public DataStructureProfile()
    {
        HookChildren(_structure);
    }

    #endregion

    #region 名称

    private string _name = string.Empty;

    /// <summary>数据结构名称。</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (SetField(ref _name, value?.Trim() ?? string.Empty))
            {
                Touch();
            }
        }
    }

    #endregion

    #region 结构类型

    private string _structureType = "JSON";

    /// <summary>结构类型（JSON / XML / SOAP 等）。</summary>
    public string StructureType
    {
        get => _structureType;
        set
        {
            if (SetField(ref _structureType, value))
            {
                Touch();
            }
        }
    }

    #endregion

    #region 最后修改时间

    private DateTime _lastModifiedAt = DateTime.Now;

    /// <summary>最后修改时间。</summary>
    public DateTime LastModifiedAt
    {
        get => _lastModifiedAt;
        set
        {
            if (SetField(ref _lastModifiedAt, value == default ? DateTime.Now : value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    #endregion

    #region 结构字段集合

    private ObservableCollection<DataStructureLayout> _structure = new();

    /// <summary>结构字段集合。</summary>
    public ObservableCollection<DataStructureLayout> Structure
    {
        get => _structure;
        set
        {
            ObservableCollection<DataStructureLayout> nextChildren = value ?? new ObservableCollection<DataStructureLayout>();
            if (ReferenceEquals(_structure, nextChildren))
            {
                return;
            }

            UnhookChildren(_structure);
            _structure = nextChildren;
            HookChildren(_structure);
            OnPropertyChanged();
            Touch();
        }
    }

    #endregion

    /// <summary>配置摘要文案。</summary>
    public string Summary => $"{StructureType} · 修改于 {LastModifiedAt:yyyy-MM-dd HH:mm}";

    #region 复制与加载方法

    public DataStructureProfile Clone(string name)
    {
        DataStructureProfile clone = new()
        {
            Name = name,
            StructureType = StructureType,
            LastModifiedAt = DateTime.Now
        };

        foreach (DataStructureLayout field in Structure)
        {
            clone.Structure.Add(field.Clone());
        }

        return clone;
    }

    internal void AcceptLoadedState(DateTime lastModifiedAt)
    {
        _lastModifiedAt = lastModifiedAt == default ? DateTime.Now : lastModifiedAt;
        OnPropertyChanged(nameof(LastModifiedAt));
        OnPropertyChanged(nameof(Summary));
    }

    #endregion

    #region 子节点订阅方法

    private void Children_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (DataStructureLayout field in e.OldItems)
            {
                field.ContentChanged -= Field_ContentChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (DataStructureLayout field in e.NewItems)
            {
                field.ContentChanged += Field_ContentChanged;
            }
        }

        OnPropertyChanged(nameof(Structure));
        Touch();
    }

    private void Field_ContentChanged(object? sender, EventArgs e)
    {
        Touch();
    }

    private void HookChildren(ObservableCollection<DataStructureLayout> children)
    {
        children.CollectionChanged += Children_CollectionChanged;
        foreach (DataStructureLayout field in children)
        {
            field.ContentChanged += Field_ContentChanged;
        }
    }

    private void UnhookChildren(ObservableCollection<DataStructureLayout> children)
    {
        children.CollectionChanged -= Children_CollectionChanged;
        foreach (DataStructureLayout field in children)
        {
            field.ContentChanged -= Field_ContentChanged;
        }
    }

    private void Touch()
    {
        LastModifiedAt = DateTime.Now;
    }

    #endregion
}

#endregion

#region 数据结构配置存储模型

/// <summary>
/// 数据结构配置的本地文件存储模型。
/// </summary>
public sealed class DataStructureProfileDocument : ViewModelBase
{
    /// <summary>数据结构名称。</summary>
    public string? Name { get; set; }

    /// <summary>结构类型。</summary>
    public string? StructureType { get; set; }

    /// <summary>最后修改时间。</summary>
    public DateTime LastModifiedAt { get; set; }

    /// <summary>结构字段集合。</summary>
    public List<DataStructureLayoutDocument>? Structure { get; set; }

    #region 转换方法

    public static DataStructureProfileDocument FromProfile(DataStructureProfile profile)
    {
        return new DataStructureProfileDocument
        {
            Name = profile.Name,
            StructureType = profile.StructureType,
            LastModifiedAt = profile.LastModifiedAt,
            Structure = profile.Structure.Select(DataStructureLayoutDocument.FromLayout).ToList()
        };
    }

    public DataStructureProfile ToProfile(string fallbackName, DateTime fallbackModifiedAt)
    {
        string name = string.IsNullOrWhiteSpace(fallbackName) ? "数据结构" : fallbackName.Trim();
        DataStructureProfile profile = new()
        {
            Name = name,
            StructureType = string.IsNullOrWhiteSpace(StructureType)
                ? "JSON"
                : StructureType
        };

        foreach (DataStructureLayoutDocument field in Structure ?? Enumerable.Empty<DataStructureLayoutDocument>())
        {
            profile.Structure.Add(field.ToLayout());
        }

        DateTime lastModifiedAt = LastModifiedAt == default ? fallbackModifiedAt : LastModifiedAt;
        profile.AcceptLoadedState(lastModifiedAt);
        return profile;
    }

    #endregion
}

#endregion

#region 数据结构字段存储模型

/// <summary>
/// 数据结构字段的本地文件存储模型。
/// </summary>
public sealed class DataStructureLayoutDocument : ViewModelBase
{
    /// <summary>客户端编码。</summary>
    public string? ClientCode { get; set; }

    /// <summary>MES 编码。</summary>
    public string? MesCode { get; set; }

    /// <summary>数据类型。</summary>
    public string? DataType { get; set; }

    /// <summary>默认值。</summary>
    public string? DefaultValue { get; set; }

    /// <summary>是否允许为空。</summary>
    public bool IsNull { get; set; }

    /// <summary>是否循环。</summary>
    public bool IsWhile { get; set; }

    /// <summary>循环次数。</summary>
    public int WhileCount { get; set; }

    /// <summary>保持次数。</summary>
    public int KeepCount { get; set; }

    /// <summary>XML 命名空间。</summary>
    public string? XmlNamespace { get; set; }

    /// <summary>判定值。</summary>
    public string? JudgeValue { get; set; }

    /// <summary>OK 提示文本。</summary>
    public string? OKText { get; set; }

    /// <summary>NG 提示文本。</summary>
    public string? NGText { get; set; }

    /// <summary>子字段集合。</summary>
    public List<DataStructureLayoutDocument>? Children { get; set; }

    #region 转换方法

    public static DataStructureLayoutDocument FromLayout(DataStructureLayout layout)
    {
        return new DataStructureLayoutDocument
        {
            ClientCode = layout.ClientCode,
            MesCode = layout.MesCode,
            DataType = layout.DataType,
            DefaultValue = layout.DefaultValue,
            IsNull = layout.IsNull,
            IsWhile = layout.IsWhile,
            WhileCount = layout.WhileCount,
            KeepCount = layout.KeepCount,
            XmlNamespace = layout.XmlNamespace,
            JudgeValue = layout.JudgeValue,
            OKText = layout.OKText,
            NGText = layout.NGText,
            Children = layout.Children.Select(FromLayout).ToList()
        };
    }

    public DataStructureLayout ToLayout()
    {
        DataStructureLayout layout = new()
        {
            ClientCode = ClientCode ?? string.Empty,
            MesCode = MesCode ?? string.Empty,
            DataType = DataType,
            DefaultValue = DefaultValue ?? string.Empty,
            IsNull = IsNull,
            WhileCount = IsWhile && WhileCount <= 0 ? 1 : WhileCount,
            KeepCount = KeepCount,
            XmlNamespace = XmlNamespace ?? string.Empty,
            JudgeValue = JudgeValue ?? string.Empty,
            OKText = OKText ?? string.Empty,
            NGText = NGText ?? string.Empty
        };

        foreach (DataStructureLayoutDocument child in Children ?? Enumerable.Empty<DataStructureLayoutDocument>())
        {
            layout.Children.Add(child.ToLayout());
        }

        return layout;
    }

    #endregion
}

#endregion

#region 数据结构字段模型

/// <summary>
/// 数据结构字段节点，供 TreeView 和详情抽屉绑定。
/// </summary>
public sealed class DataStructureLayout : ViewModelBase
{
    #region 构造与事件

    public DataStructureLayout()
    {
        HookChildren(_children);
    }

    internal event EventHandler? ContentChanged;

    #endregion

    /// <summary>可选数据类型列表。</summary>
    [JsonIgnore]
    public IReadOnlyList<string> DataTypes => new List<string> { "String", "Bool", "Int", "Double", "DateTime", "Array", "List", "Model", "StepModel","NULL", "XMLNamespace", "XMLPROPERTY", "JSON","SOAP" };

    #region 选中状态

    private bool _isSelected;

    /// <summary>节点选中状态。</summary>
    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (Equals(_isSelected, value))
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region 客户端编码

    private string _clientCode = string.Empty;

    /// <summary>客户端编码。</summary>
    public string ClientCode
    {
        get => _clientCode;
        set => SetContentField(ref _clientCode, value ?? string.Empty);
    }

    #endregion

    #region MES 编码

    private string _mesCode = string.Empty;

    /// <summary>MES 编码。</summary>
    public string MesCode
    {
        get => _mesCode;
        set => SetContentField(ref _mesCode, value ?? string.Empty);
    }

    #endregion

    #region 数据类型

    private string _dataType = "String";

    /// <summary>数据类型。</summary>
    public string DataType
    {
        get => _dataType;
        set => SetContentField(ref _dataType, value);
    }

    #endregion

    #region 默认值

    private string _defaultValue = string.Empty;

    /// <summary>默认值。</summary>
    public string DefaultValue
    {
        get => _defaultValue;
        set => SetContentField(ref _defaultValue, value ?? string.Empty);
    }

    #endregion

    #region 允许为空

    private bool _isNull;

    /// <summary>是否允许为空。</summary>
    public bool IsNull
    {
        get => _isNull;
        set => SetContentField(ref _isNull, value);
    }

    #endregion

    /// <summary>是否循环（由循环次数派生）。</summary>
    public bool IsWhile
    {
        get => _whileCount > 0;
    }

    #region 循环次数

    private int _whileCount;

    /// <summary>循环次数。</summary>
    public int WhileCount
    {
        get => _whileCount;
        set => SetContentField(ref _whileCount, value);
    }

    #endregion

    #region 保持次数

    private int _keepCount;

    /// <summary>保持次数。</summary>
    public int KeepCount
    {
        get => _keepCount;
        set => SetContentField(ref _keepCount, value);
    }

    #endregion

    #region XML 命名空间

    private string _xmlNamespace = string.Empty;

    /// <summary>XML 命名空间。</summary>
    public string XmlNamespace
    {
        get => _xmlNamespace;
        set => SetContentField(ref _xmlNamespace, value ?? string.Empty);
    }

    #endregion

    #region 判定值

    private string _judgeValue = string.Empty;

    /// <summary>判定值。</summary>
    public string JudgeValue
    {
        get => _judgeValue;
        set => SetContentField(ref _judgeValue, value ?? string.Empty);
    }

    #endregion

    #region OK 文本

    private string _okText = string.Empty;

    /// <summary>OK 提示文本。</summary>
    public string OKText
    {
        get => _okText;
        set => SetContentField(ref _okText, value ?? string.Empty);
    }

    #endregion

    #region NG 文本

    private string _ngText = string.Empty;

    /// <summary>NG 提示文本。</summary>
    public string NGText
    {
        get => _ngText;
        set => SetContentField(ref _ngText, value ?? string.Empty);
    }

    #endregion

    #region 子字段集合

    private ObservableCollection<DataStructureLayout> _children = new();

    /// <summary>子字段集合。</summary>
    public ObservableCollection<DataStructureLayout> Children
    {
        get => _children;
        set
        {
            ObservableCollection<DataStructureLayout> nextChildren = value ?? new ObservableCollection<DataStructureLayout>();
            if (ReferenceEquals(_children, nextChildren))
            {
                return;
            }

            UnhookChildren(_children);
            _children = nextChildren;
            HookChildren(_children);
            OnPropertyChanged();
            OnContentChanged();
        }
    }

    #endregion

    #region 复制方法

    public DataStructureLayout Clone()
    {
        DataStructureLayout clone = new()
        {
            MesCode = MesCode,
            ClientCode = ClientCode,
            DataType = DataType,
            DefaultValue = DefaultValue,
            IsNull = IsNull,
            WhileCount = WhileCount,
            KeepCount = KeepCount,
            XmlNamespace = XmlNamespace,
            JudgeValue = JudgeValue,
            OKText = OKText,
            NGText = NGText
        };

        foreach (DataStructureLayout child in Children)
        {
            clone.Children.Add(child.Clone());
        }

        return clone;
    }

    #endregion

    #region 子节点订阅方法

    private void Children_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (DataStructureLayout field in e.OldItems)
            {
                field.ContentChanged -= Child_ContentChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (DataStructureLayout field in e.NewItems)
            {
                field.ContentChanged += Child_ContentChanged;
            }
        }

        OnPropertyChanged(nameof(Children));
        OnContentChanged();
    }

    private void Child_ContentChanged(object? sender, EventArgs e)
    {
        OnContentChanged();
    }

    private void HookChildren(ObservableCollection<DataStructureLayout> children)
    {
        children.CollectionChanged += Children_CollectionChanged;
        foreach (DataStructureLayout field in children)
        {
            field.ContentChanged += Child_ContentChanged;
        }
    }

    private void UnhookChildren(ObservableCollection<DataStructureLayout> children)
    {
        children.CollectionChanged -= Children_CollectionChanged;
        foreach (DataStructureLayout field in children)
        {
            field.ContentChanged -= Child_ContentChanged;
        }
    }

    #endregion

    #region 内容变更通知方法

    private bool SetContentField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (!SetField(ref field, value, propertyName))
        {
            return false;
        }

        OnContentChanged();
        return true;
    }

    private void OnContentChanged()
    {
        ContentChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}

#endregion
