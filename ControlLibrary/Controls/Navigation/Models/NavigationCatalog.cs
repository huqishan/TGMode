using ControlLibrary;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ControlLibrary.Controls.Navigation.Models;

public static class NavigationCatalog
{
    public static List<ControlInfoDataItem> CreateItems()
    {
        return new List<ControlInfoDataItem>
        {
            new("首页", IconFactory.House, "WpfApp.Views.Home.HomeView, WpfApp", null, description: "概览"),
            new("工位预览", IconFactory.Cpu, "Module.StationTest.Features.Views.StationPreviewView, Module.StationTest", null, description: "精简信息"),
            new("MES", IconFactory.Boxes, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("接口配置", IconFactory.PlugZap, "Module.MES.Features.ApiConfig.Views.ApiConfigView, Module.MES", null),
                    new("结构配置", IconFactory.Network, "Module.MES.Features.DataStructureConfig.Views.DataStructureConfigView, Module.MES", null),
                    new("通讯配置", IconFactory.MessageSquareCode, "Module.MES.Features.SystemConfig.Views.MesSystemConfigView, Module.MES", null)
                },
                description: "制造执行"),
            new("设备管理", IconFactory.Cpu, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("设备通信配置", IconFactory.Router, "Module.Communication.Features.DeviceCommunicationConfig.Views.DeviceCommunicationConfigView, Module.Communication", null),
                    new("协议配置", IconFactory.FileCog, "Module.Communication.Features.ProtocolConfig.Views.ProtocolConfigView, Module.Communication", null)
                },
                description: "设备"),
            new("业务管理", IconFactory.Cpu, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("业务配置", IconFactory.Workflow, "Module.Business.Features.BusinessConfiguration.Views.BusinessConfigurationView, Module.Business", null),
                    new("方案配置", IconFactory.FileCog, "Module.Business.Features.SchemeConfiguration.Views.SchemeConfigurationView, Module.Business", null),
                    new("工位配置", IconFactory.Cpu, "Module.Business.Features.StationConfiguration.Views.StationConfigurationView, Module.Business", null),
                    new("脚本管理", IconFactory.Workflow, "Module.Business.Features.LuaScriptConfiguration.Views.LuaScriptView, Module.Business", null),
                },
                description: "业务"),
            new("数据管理", IconFactory.Cpu, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("测试数据", IconFactory.Router, "WpfApp.Views.DataManagement.TestDataView, WpfApp", null),
                    new("MES通讯数据", IconFactory.Workflow, string.Empty, null),
                    new("数据源配置", IconFactory.FileCog, "WpfApp.Views.DataManagement.DataSourceConfigView, WpfApp", null)
                },
                description: "数据"),
            new("用户管理", IconFactory.Cpu, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("账号", IconFactory.Router, "Module.User.Features.AccountManagement.Views.AccountManagementView, Module.User", null),
                    new("权限配置", IconFactory.Workflow, "Module.User.Features.PermissionConfiguration.Views.PermissionConfigurationView, Module.User", null)
                },
                description: "用户"),
        };
    }
}
