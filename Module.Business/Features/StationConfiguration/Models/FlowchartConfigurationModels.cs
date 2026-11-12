using ControlLibrary;
using ControlLibrary.Controls.FlowchartEditor.Models;
using Module.Business.Features.StationConfiguration;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json.Serialization;

namespace Module.Business.Features.StationConfiguration.Models;
/// <summary>
/// 流程图配置根对象，统一保存多个流程图配置。
/// </summary>
public sealed class FlowchartConfigurationCatalog
{
    /// <summary>
    /// 已保存的流程图配置集合。
    /// </summary>
    public ObservableCollection<FlowchartProfile> Flowcharts { get; set; } = new();
}
