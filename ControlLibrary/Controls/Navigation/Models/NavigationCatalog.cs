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
            new("首页", IconFactory.Home, "WpfApp.Views.Home.HomeView, WpfApp", null, description: "概览"),
            new("工位预览", IconFactory.Preview, "Module.StationTest.Features.Views.StationPreviewView, Module.StationTest", null, description: "精简信息"),
            new("MES", IconFactory.Mes, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("接口配置", IconFactory.Api, "Module.MES.Features.ApiConfig.Views.ApiConfigView, Module.MES", null),
                    new("结构配置", IconFactory.Structure, "Module.MES.Features.DataStructureConfig.Views.DataStructureConfigView, Module.MES", null),
                    new("通讯配置", IconFactory.Message, "Module.MES.Features.SystemConfig.Views.MesSystemConfigView, Module.MES", null)
                },
                description: "制造执行"),
            new("设备管理", IconFactory.Device, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("设备通信配置", IconFactory.Throughput, "Module.Communication.Features.DeviceCommunicationConfig.Views.DeviceCommunicationConfigView, Module.Communication", null),
                    new("协议配置", IconFactory.Protocol, "Module.Communication.Features.ProtocolConfig.Views.ProtocolConfigView, Module.Communication", null)
                },
                description: "设备"),
            new("业务管理", IconFactory.Business, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("业务配置", IconFactory.BusinessConfig, "Module.Business.Features.BusinessConfiguration.Views.BusinessConfigurationView, Module.Business", null),
                    new("方案配置", IconFactory.Scheme, "Module.Business.Features.SchemeConfiguration.Views.SchemeConfigurationView, Module.Business", null),
                    new("工位配置", IconFactory.WorkstationInfo, "Module.Business.Features.StationConfiguration.Views.StationConfigurationView, Module.Business", null),
                    new("脚本管理", IconFactory.Lua, "Module.Business.Features.LuaScriptConfiguration.Views.LuaScriptView, Module.Business", null),
                },
                description: "业务"),
            new("数据管理", IconFactory.Data, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("测试数据", IconFactory.TestData, "WpfApp.Views.DataManagement.TestDataView, WpfApp", null),
                    new("MES交互数据", IconFactory.InteractionData, "Module.MES.Features.MesInteractionData.Views.MesInteractionDataView, Module.MES", null),
                    new("数据源配置", IconFactory.DataSource, "WpfApp.Views.DataManagement.DataSourceConfigView, WpfApp", null)
                },
                description: "数据"),
            new("用户管理", IconFactory.User, null,
                new ObservableCollection<ControlInfoDataItem>
                {
                    new("账号", IconFactory.Account, "Module.User.Features.AccountManagement.Views.AccountManagementView, Module.User", null),
                    new("权限配置", IconFactory.Permission, "Module.User.Features.PermissionConfiguration.Views.PermissionConfigurationView, Module.User", null)
                },
                description: "用户"),
        };
    }
}
