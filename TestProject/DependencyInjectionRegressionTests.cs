using System;
using Autofac;
using ControlLibrary.Controls.MessageDialog;
using Module.MES.Features.ApiConfig.ViewModels;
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
        StationPreviewViewModel viewModel = container.Resolve<StationPreviewViewModel>();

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
        StationPreviewViewModel viewModel = container.Resolve<StationPreviewViewModel>();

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
