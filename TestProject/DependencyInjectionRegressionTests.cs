using System;
using Autofac;
using ControlLibrary.Controls.MessageDialog;
using Module.MES.Features.ApiConfig.ViewModels;
using Module.StationTest.Features.Services;
using Module.StationTest.Features.ViewModels;
using Module.User.Features.AccountManagement.Services;
using Module.User.Features.Authentication.Services;
using Shared.Infrastructure.DependencyInjection;
using Shared.Infrastructure.Events;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using WpfApp;
using WpfApp.ViewModels;

namespace TestProject;

[TestFixture]
public sealed class DependencyInjectionRegressionTests
{
    [SetUp]
    public void SetUp()
    {
        EnsureWpfThreadContext();
        CurrentUserSession.SignOut();
    }

    [TearDown]
    public void TearDown()
    {
        CurrentUserSession.SignOut();
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void Container_CanResolve_RuntimeViewsAndViewModels()
    {
        using IContainer container = BuildApplicationContainer();

        LoginWindow loginWindow = container.Resolve<LoginWindow>();
        MessageDialog messageDialog = container.Resolve<MessageDialog>();
        LoginWindowViewModel loginWindowViewModel = container.Resolve<LoginWindowViewModel>();
        ApiConfigViewModel apiConfigViewModel = container.Resolve<ApiConfigViewModel>();
        StationPreviewViewModel stationPreviewViewModel = container.Resolve<StationPreviewViewModel>();
        using TestViewModel testViewModel = container.Resolve<TestViewModel>();

        Assert.Multiple(() =>
        {
            Assert.That(loginWindow, Is.Not.Null);
            Assert.That(messageDialog, Is.Not.Null);
            Assert.That(loginWindowViewModel, Is.Not.Null);
            Assert.That(apiConfigViewModel, Is.Not.Null);
            Assert.That(stationPreviewViewModel, Is.Not.Null);
            Assert.That(testViewModel, Is.Not.Null);
        });

        loginWindow.Close();
        messageDialog.Close();
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void LoginWindowViewModel_TryLogin_WithBuiltInAdminPassword_ReturnsTrue()
    {
        using IContainer container = BuildApplicationContainer();
        LoginWindowViewModel viewModel = container.Resolve<LoginWindowViewModel>();

        bool succeeded = viewModel.TryLogin(AccountConfigurationStore.BuiltInAdminPassword);

        Assert.Multiple(() =>
        {
            Assert.That(succeeded, Is.True);
            Assert.That(CurrentUserSession.Current, Is.Not.Null);
        });
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void LoginWindowViewModel_TryLogin_WithInvalidPassword_ReturnsFalse()
    {
        using IContainer container = BuildApplicationContainer();
        LoginWindowViewModel viewModel = container.Resolve<LoginWindowViewModel>();

        bool succeeded = viewModel.TryLogin("invalid-password");

        Assert.Multiple(() =>
        {
            Assert.That(succeeded, Is.False);
            Assert.That(CurrentUserSession.Current, Is.Null);
        });
    }

    /// <summary>工位预览集合中的所有卡片共享容器单例事件聚合器，并完成初始化。</summary>
    [Test]
    [Apartment(ApartmentState.STA)]
    public void StationPreviewViewModel_StationsShareInjectedEventAggregator()
    {
        using IContainer container = BuildApplicationContainer();
        IEventAggregator eventAggregator = container.Resolve<IEventAggregator>();

        // 工位来源为工位配置读取器：注入测试桩提供 6 个工位，保持原有数量断言。
        using ILifetimeScope scope = container.BeginLifetimeScope(builder =>
            builder.RegisterInstance(new FakeStationProfileProvider(
                "装配检测工位", "绝缘耐压工位", "气密检测工位", "EOL 综合工位", "充电回路工位", "BMS 标定工位"))
                .As<IStationProfileProvider>());
        StationPreviewViewModel viewModel = scope.Resolve<StationPreviewViewModel>();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Stations, Has.Count.EqualTo(6));
            Assert.That(viewModel.Stations.Select(station => station.EventAggregator), Is.All.SameAs(eventAggregator));
            Assert.That(viewModel.Stations.Select(station => station.Model), Is.All.Not.Null);
            Assert.That(viewModel.SummaryText, Does.Contain("共 6 个工位"));
        });
    }

    /// <summary>单工位卡片的开始 / 暂停 / 停止命令按状态流转并刷新命令可用性。</summary>
    [Test]
    [Apartment(ApartmentState.STA)]
    public void TestViewModel_StartPauseStopCommands_UpdateStatus()
    {
        using IContainer container = BuildApplicationContainer();
        using TestViewModel viewModel = container.Resolve<TestViewModel>();

        Assert.That(viewModel.StartCommand.CanExecute(null), Is.True);

        viewModel.StartCommand.Execute(null);
        Assert.That(viewModel.Model.Status, Is.EqualTo("RUNNING"));
        Assert.That(viewModel.StartCommand.CanExecute(null), Is.False);

        viewModel.PauseCommand.Execute(null);
        Assert.That(viewModel.Model.Status, Is.EqualTo("PAUSED"));

        viewModel.StopCommand.Execute(null);
        Assert.That(viewModel.Model.Status, Is.EqualTo("STOPPED"));
        Assert.That(viewModel.StartCommand.CanExecute(null), Is.True);
    }

    /// <summary>详细工位视图切换与每工位独立数据：步骤集合、日志、报警与删除当前项目。</summary>
    [Test]
    [Apartment(ApartmentState.STA)]
    public void StationPreviewViewModel_DetailViewSwitch_WithPerStationData()
    {
        using IContainer container = BuildApplicationContainer();

        // 注入 2 个工位的配置测试桩：覆盖选中工位与 Stations[1] 的独立数据断言。
        using ILifetimeScope scope = container.BeginLifetimeScope(builder =>
            builder.RegisterInstance(new FakeStationProfileProvider("装配检测工位", "绝缘耐压工位"))
                .As<IStationProfileProvider>());
        StationPreviewViewModel viewModel = scope.Resolve<StationPreviewViewModel>();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.IsCompactView, Is.True);
            Assert.That(viewModel.IsDetailView, Is.False);
            Assert.That(viewModel.SelectedStation, Is.SameAs(viewModel.Stations[0]));
            Assert.That(viewModel.Stations.Select(station => station.Steps.Count), Is.All.EqualTo(16));
            Assert.That(viewModel.Stations.Select(station => station.Logs.Count), Is.All.EqualTo(0));
            Assert.That(viewModel.Stations.Select(station => station.Alarms.Count), Is.All.EqualTo(0));
        });

        viewModel.IsDetailView = true;
        Assert.That(viewModel.IsCompactView, Is.False);

        TestViewModel running = viewModel.SelectedStation!;
        running.StartCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(running.Model.CurrentItem, Does.StartWith("第 1 项"));
            Assert.That(running.RemoveCurrentItemCommand.CanExecute(null), Is.True);
            Assert.That(running.Logs, Is.Not.Empty);
        });

        running.RemoveCurrentItemCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(running.Steps, Has.Count.EqualTo(15));
            Assert.That(running.Steps.Select(step => step.Index), Is.EqualTo(Enumerable.Range(1, 15)));
            Assert.That(viewModel.Stations[1].Steps.Count, Is.EqualTo(16));
        });

        viewModel.IsDetailView = false;
        Assert.That(viewModel.IsCompactView, Is.True);
    }

    /// <summary>方案目录驱动方案下拉与步骤联动，页面标题跟随视图切换。</summary>
    [Test]
    [Apartment(ApartmentState.STA)]
    public void StationPreviewViewModel_SchemeCatalog_DrivesStepsAndTitle()
    {
        using IContainer container = BuildApplicationContainer();
        using ILifetimeScope scope = container.BeginLifetimeScope(builder =>
        {
            builder.RegisterInstance(new FakeStationProfileProvider("装配检测工位", "绝缘耐压工位"))
                .As<IStationProfileProvider>();
            builder.RegisterInstance(new FakeSchemeCatalogProvider(
                ("方案A · 静态检测", new[] { "上电检测", "充电回路" }),
                ("方案B · 耐压检测", new[] { "耐压检测" })))
                .As<ISchemeCatalogProvider>();
        });
        StationPreviewViewModel viewModel = scope.Resolve<StationPreviewViewModel>();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Stations.Select(station => station.Model.Scheme), Is.All.EqualTo("方案A · 静态检测"));
            Assert.That(
                viewModel.Stations[0].Model.SchemeOptions,
                Is.EqualTo(new[] { "方案A · 静态检测", "方案B · 耐压检测" }));
            // 方案 A 配置 2 个业务步骤，每个步骤生成 3 个演示测试项。
            Assert.That(viewModel.Stations.Select(station => station.Steps.Count), Is.All.EqualTo(6));
            Assert.That(viewModel.Title, Does.Contain("精简信息"));
        });

        viewModel.IsDetailView = true;
        Assert.That(viewModel.Title, Does.Contain("详细工位"));

        TestViewModel station = viewModel.SelectedStation!;
        station.Model.Scheme = "方案B · 耐压检测";
        Assert.Multiple(() =>
        {
            Assert.That(station.Steps, Has.Count.EqualTo(3));
            Assert.That(station.Steps.Select(step => step.Group), Is.All.EqualTo("耐压检测"));
            Assert.That(station.Model.Status, Is.EqualTo("READY"));
        });
    }

    /// <summary>工位配置读取测试桩：按传入名称返回固定的启用工位列表。</summary>
    private sealed class FakeStationProfileProvider : IStationProfileProvider
    {
        private readonly StationProfileInfo[] _stations;

        public FakeStationProfileProvider(params string[] stationNames)
        {
            _stations = stationNames
                .Select((name, index) => new StationProfileInfo(name, $"E5{index + 1:0000}"))
                .ToArray();
        }

        public IReadOnlyList<StationProfileInfo> GetEnabledStations() => _stations;
    }

    /// <summary>方案目录读取测试桩：按传入的方案与业务步骤分组返回固定的方案列表。</summary>
    private sealed class FakeSchemeCatalogProvider : ISchemeCatalogProvider
    {
        private readonly (string Name, string[] Groups)[] _schemes;

        public FakeSchemeCatalogProvider(params (string Name, string[] Groups)[] schemes)
        {
            _schemes = schemes;
        }

        public IReadOnlyList<SchemeInfo> GetSchemes() =>
            _schemes.Select(scheme => new SchemeInfo(scheme.Name, scheme.Groups)).ToArray();
    }

    private static IContainer BuildApplicationContainer()
    {
        return ServiceCollectionHelper.Build(builder =>
        {
            Type compositionType = typeof(LoginWindow).Assembly
                .GetType("WpfApp.WpfAppComposition", throwOnError: true)!;

            MethodInfo registerMethod = compositionType.GetMethod(
                "Register",
                BindingFlags.Public | BindingFlags.Static)
                ?? throw new InvalidOperationException("WpfAppComposition.Register was not found.");

            registerMethod.Invoke(null, [builder]);
        });
    }

    private static void EnsureWpfThreadContext()
    {
        _ = Application.Current ?? new Application();
        EnsureApplicationResources();

        if (SynchronizationContext.Current is not DispatcherSynchronizationContext)
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        }
    }

    private static void EnsureApplicationResources()
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        if (dictionaries.Any(dictionary => dictionary.Source?.OriginalString?.Contains(
                "AppDictionary.xaml",
                StringComparison.OrdinalIgnoreCase) == true))
        {
            return;
        }

        string[] resourcePaths =
        [
            "Resources/Themes/DarkTheme.xaml",
            "Resources/AppDictionary.xaml",
            "Resources/TabControlStyles.xaml",
            "Resources/ComboBoxStyle.xaml",
            "Resources/TextBoxStyle.xaml",
            "Resources/ScrollBarStyle.xaml",
            "Resources/DataGridStyle.xaml",
            "Resources/ButtonStyle.xaml",
            "Resources/TitleStyle.xaml",
            "Resources/BorderStyle.xaml",
            "Resources/StationPreviewStyles.xaml",
            "Resources/LabelStyle.xaml",
            "Resources/ListBoxStyle.xaml",
            "Resources/ContextMenuStyle.xaml",
            "Resources/ToolTipStyle.xaml",
            "Resources/Language/ZhCN.xaml"
        ];

        foreach (string resourcePath in resourcePaths)
        {
            dictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"/WpfApp;component/{resourcePath}", UriKind.Relative)
            });
        }
    }
}
