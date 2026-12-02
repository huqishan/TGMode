using System.Windows;
using System.Windows.Controls;

namespace ControlLibrary.Controls.Pagination.Control
{
    /// <summary>分页页码按钮：IsActive 标记当前页，供样式高亮。</summary>
    public class PagerButton : Button
    {
        public static readonly DependencyProperty IsActiveProperty =
            DependencyProperty.Register(
                nameof(IsActive),
                typeof(bool),
                typeof(PagerButton),
                new PropertyMetadata(false));

        /// <summary>是否为当前页。</summary>
        public bool IsActive
        {
            get => (bool)GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }
    }
}
