using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ControlLibrary
{
    /// <summary>
    /// ViewModel 基类：提供属性变更通知与 SetField 辅助方法，供 ViewModel 与 PresentationModel 继承。
    /// </summary>
    public abstract class ViewModelBase : INotifyPropertyChanged
    {
        #region 通知事件

        public event PropertyChangedEventHandler? PropertyChanged;

        #endregion
        #region 属性通知方法

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
        protected bool SetField<T>(ref T field, T value, bool trimString, [CallerMemberName] string? propertyName = null)
        {
            object? normalizedValue = value;
            if (trimString && value is string stringValue)
            {
                normalizedValue = stringValue.Trim();
            }

            if (Equals(field, normalizedValue))
            {
                return false;
            }

            field = (T)normalizedValue!;
            OnPropertyChanged(propertyName);
            return true;
        }
        public void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }

    /// <summary>
    /// 同步命令封装，用于把按钮点击从后台事件迁移到 ViewModel。
    /// </summary>
    public sealed class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Predicate<object?>? _canExecute;
        private readonly Dispatcher? _dispatcher;

        public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
            _dispatcher = CommandThreadingHelper.ResolveDispatcher();
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter)
        {
            return _canExecute?.Invoke(parameter) ?? true;
        }

        public void Execute(object? parameter)
        {
            _execute(parameter);
        }

        public void RaiseCanExecuteChanged()
        {
            CommandThreadingHelper.RaiseCanExecuteChangedCore(CanExecuteChanged, _dispatcher, this);
        }
    }

    /// <summary>
    /// 异步命令封装，防止接口测试期间重复触发同一个耗时操作。
    /// </summary>
    public sealed class AsyncRelayCommand : ICommand
    {
        private readonly Func<object?, Task> _executeAsync;
        private readonly Predicate<object?>? _canExecute;
        private readonly Dispatcher? _dispatcher;
        private bool _isExecuting;

        public AsyncRelayCommand(Func<object?, Task> executeAsync, Predicate<object?>? canExecute = null)
        {
            _executeAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));
            _canExecute = canExecute;
            _dispatcher = CommandThreadingHelper.ResolveDispatcher();
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter)
        {
            return !_isExecuting && (_canExecute?.Invoke(parameter) ?? true);
        }

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
            {
                return;
            }

            try
            {
                _isExecuting = true;
                RaiseCanExecuteChanged();
                await _executeAsync(parameter);
            }
            finally
            {
                _isExecuting = false;
                RaiseCanExecuteChanged();
            }
        }

        public void RaiseCanExecuteChanged()
        {
            CommandThreadingHelper.RaiseCanExecuteChangedCore(CanExecuteChanged, _dispatcher, this);
        }
    }

    internal static class CommandThreadingHelper
    {
        internal static Dispatcher? ResolveDispatcher()
        {
            Dispatcher? applicationDispatcher = Application.Current?.Dispatcher;
            if (applicationDispatcher is not null &&
                IsUsableDispatcher(applicationDispatcher) &&
                applicationDispatcher.CheckAccess())
            {
                return applicationDispatcher;
            }

            if (System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA)
            {
                Dispatcher currentDispatcher = Dispatcher.CurrentDispatcher;
                if (IsUsableDispatcher(currentDispatcher))
                {
                    return currentDispatcher;
                }
            }

            return IsUsableDispatcher(applicationDispatcher) ? applicationDispatcher : null;
        }

        internal static void RaiseCanExecuteChangedCore(EventHandler? handler, Dispatcher? dispatcher, object sender)
        {
            if (handler is null)
            {
                return;
            }

            if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished || dispatcher.CheckAccess())
            {
                handler(sender, EventArgs.Empty);
                return;
            }

            _ = dispatcher.BeginInvoke(
                DispatcherPriority.DataBind,
                new Action(() => handler(sender, EventArgs.Empty)));
        }

        private static bool IsUsableDispatcher(Dispatcher? dispatcher)
        {
            return dispatcher is not null &&
                   !dispatcher.HasShutdownStarted &&
                   !dispatcher.HasShutdownFinished;
        }
    }
}
