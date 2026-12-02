using System.Windows;
using System.Windows.Threading;

namespace ControlLibrary.Helpers
{
    /// <summary>
    /// 焦点辅助附加属性：绑定的布尔值变为 true 时（含初始 true）自动聚焦目标元素，
    /// 用于「隐藏后再显示即聚焦」这类无法用 FocusManager.FocusedElement 覆盖的场景。
    /// </summary>
    public static class FocusHelper
    {
        /// <summary>IsFocused 附加属性：true 时延迟一帧聚焦宿主元素，避免同帧内焦点被布局覆盖。</summary>
        public static readonly DependencyProperty IsFocusedProperty =
            DependencyProperty.RegisterAttached(
                "IsFocused",
                typeof(bool),
                typeof(FocusHelper),
                new PropertyMetadata(false, OnIsFocusedChanged));

        /// <summary>设置 IsFocused 附加属性，通常在 XAML 中绑定显隐状态。</summary>
        public static void SetIsFocused(DependencyObject element, bool value) =>
            element.SetValue(IsFocusedProperty, value);

        /// <summary>读取 IsFocused 附加属性。</summary>
        public static bool GetIsFocused(DependencyObject element) =>
            (bool)element.GetValue(IsFocusedProperty);

        /// <summary>绑定位变为 true 时，在布局完成后聚焦宿主元素。</summary>
        private static void OnIsFocusedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is not true || d is not UIElement element)
            {
                return;
            }

            element.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => element.Focus());
        }
    }
}


