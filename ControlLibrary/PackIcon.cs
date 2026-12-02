using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ControlLibrary
{
    /// <summary>
    /// iconfont 字体图标控件，用法对齐 MaterialDesign 的 PackIcon：
    /// 以 Kind 指定图标名（iconfont.css 类名去掉 icon- 前缀，忽略大小写），
    /// 例如 &lt;ctl:PackIcon Kind="yulan" FontSize="24" Foreground="#0288D1"/&gt;。
    /// 继承 TextBlock，FontSize / Foreground / Width / Height 等原生属性直接可用；
    /// 颜色随 Foreground 或上级 DynamicResource 刷子变化。
    /// </summary>
    public class PackIcon : TextBlock
    {
        /// <summary>Kind 依赖属性。</summary>
        public static readonly DependencyProperty KindProperty =
            DependencyProperty.Register(
                nameof(Kind),
                typeof(string),
                typeof(PackIcon),
                new FrameworkPropertyMetadata(string.Empty, OnKindChanged));

        /// <summary>图标名，与 <see cref="IconFactory"/> 码位表的键一致。</summary>
        public string Kind
        {
            get => (string)GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        /// <summary>Rotation 依赖属性（顺时针角度，用于图标转向，如末页旋转 180 度当首页）。</summary>
        public static readonly DependencyProperty RotationProperty =
            DependencyProperty.Register(
                nameof(Rotation),
                typeof(double),
                typeof(PackIcon),
                new FrameworkPropertyMetadata(0.0, OnRotationChanged));

        /// <summary>图标旋转角度（度）。</summary>
        public double Rotation
        {
            get => (double)GetValue(RotationProperty);
            set => SetValue(RotationProperty, value);
        }

        /// <summary>静态构造：默认字体固定为 iconfont，实例上仍可覆盖 FontFamily。</summary>
        static PackIcon()
        {
            FontFamilyProperty.OverrideMetadata(
                typeof(PackIcon),
                new FrameworkPropertyMetadata(IconFactory.Font));
        }

        /// <summary>Kind 变化时更新显示的字形文本；未注册的图标名显示为空。</summary>
        private static void OnKindChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((PackIcon)d).Text = IconFactory.GetGlyph(e.NewValue as string ?? string.Empty);
        }

        /// <summary>Rotation 变化时应用旋转变换。</summary>
        private static void OnRotationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((PackIcon)d).LayoutTransform = new RotateTransform((double)e.NewValue);
        }
    }
}
