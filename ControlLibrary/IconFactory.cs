using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ControlLibrary
{
    /// <summary>
    /// 统一图标入口：按图标名创建图标元素，并承载 iconfont 字体（WpfApp/Resources/Ico/iconfont.ttf）
    /// 的字体引用与码位映射。图标名为 iconfont.css 类名去掉 icon- 前缀，忽略大小写。
    /// Create 时码位表已注册的图标名渲染为字体图标（TextBlock），
    /// 未注册的图标名回退到内置矢量 path 图标（Viewbox + Path），
    /// 都没有时返回等尺寸的空占位。
    /// </summary>
    public static class IconFactory
    {
        // 功能性矢量图标（导航控件内部使用）。
        public const string Menu = "menu";
        public const string ArrowLeft = "arrow-left";
        public const string ChevronRight = "chevron-right";
        public const string ChevronDown = "chevron-down";
        public const string Search = "search";

        // 导航栏图标（iconfont 字体图标，条目由运行时解析 iconfont.json 自动注册）。
        public const string Home = "home";
        public const string Preview = "s1";
        public const string WorkstationInfo = "gongweixinxi";
        public const string Mes = "MES";
        public const string Api = "APIguanli";
        public const string Structure = "zuzhijiegou";
        public const string Message = "message";
        public const string Device = "shebeiguanli";
        public const string Throughput = "Throughput";
        public const string Protocol = "sanfangxieyi";
        public const string Business = "yewuguanli";
        public const string BusinessConfig = "yewupeizhi";
        public const string Scheme = "fanganpeizhi";
        public const string Lua = "Pyw";
        public const string Data = "shujuguanli";
        public const string TestData = "ceshijilu";
        public const string InteractionData = "a-3jiaohushujufenxi";
        public const string DataSource = "shujuyuanpeizhi";
        public const string User = "yonghuguanli";
        public const string Account = "zhanghaoguanli";
        public const string Permission = "quanxianpeizhi";
        public const string Settings = "shezhi";
        public const string PaginationPrevious = "a-diyiye1";
        public const string PaginationNext = "a-diyiye2";
        public const string PaginationLast = "a-diyiye3";

        /// <summary>
        /// iconfont 字体。优先用输出目录中的字体文件（绝对文件 URI，WPF 加载最稳定），
        /// 文件缺失时回退到程序集内嵌资源（pack URI 指向字体所在目录，而非具体文件）。
        /// 族名取自 iconfont.css 的 font-family。
        /// </summary>
        public static FontFamily Font { get; } = CreateFontFamily();

        /// <summary>
        /// 统一图标注册表：矢量条目手写维护，iconfont 字体条目运行时从 iconfont.json 解析（BuildIcons），
        /// 键为图标名（font_class），忽略大小写。
        /// </summary>
        private static readonly IReadOnlyDictionary<string, IconDefinition> Icons = BuildIcons();

        /// <summary>字体图标常量清单，启动时逐项校验注册表完整性（缺项 = iconfont 包过期）。</summary>
        private static readonly string[] FontIconNames =
        [
            Home, Preview, WorkstationInfo, Mes, Api, Structure, Message, Device, Throughput,
            Protocol, Business, BusinessConfig, Scheme, Lua, Data, TestData, InteractionData,
            DataSource, User, Account, Permission, Settings,
            PaginationPrevious, PaginationNext, PaginationLast
        ];

        static IconFactory()
        {
            List<string> missing = FontIconNames.Where(name => !Icons.ContainsKey(name)).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"iconfont 注册表缺少图标: {string.Join(", ", missing)}。" +
                    "请重新下载 iconfont 包，覆盖 Resources/Ico/iconfont.ttf 与 iconfont.json，" +
                    "并在 IconFactory 常量区同步图标名。");
            }
        }

        /// <summary>手写矢量条目 + 从输出目录 iconfont.json 解析的字体条目，合并为统一注册表。</summary>
        private static IReadOnlyDictionary<string, IconDefinition> BuildIcons()
        {
            Dictionary<string, IconDefinition> icons = new(StringComparer.OrdinalIgnoreCase)
            {
                // 功能性矢量图标（导航控件内部使用）。
                [Menu] = new IconDefinition(Paths: ["M4 5h16", "M4 12h16", "M4 19h16"]),
                [ArrowLeft] = new IconDefinition(Paths: ["m12 19-7-7 7-7", "M19 12H5"]),
                [ChevronRight] = new IconDefinition(Paths: ["m9 6 6 6-6 6"]),
                [ChevronDown] = new IconDefinition(Paths: ["m6 9 6 6 6-6"]),
                [Search] = new IconDefinition(Paths: ["m21 21-4.34-4.34"], Circles: [new CircleSpec(11, 11, 8)])
            };

            foreach ((string name, string glyph) in LoadFontGlyphs())
            {
                icons[name] = new IconDefinition(Glyph: glyph);
            }

            return icons;
        }

        /// <summary>解析 iconfont.json（结构：glyphs[].font_class / glyphs[].unicode_decimal）。</summary>
        private static IEnumerable<(string Name, string Glyph)> LoadFontGlyphs()
        {
            string manifestPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Resources", "Ico", "iconfont.json");
            if (!System.IO.File.Exists(manifestPath))
            {
                throw new System.IO.FileNotFoundException(
                    $"iconfont 清单缺失: {manifestPath}。请把下载包中的 iconfont.json 放入该目录。",
                    manifestPath);
            }

            using JsonDocument document = JsonDocument.Parse(System.IO.File.ReadAllText(manifestPath));
            foreach (JsonElement glyph in document.RootElement.GetProperty("glyphs").EnumerateArray())
            {
                string? name = glyph.GetProperty("font_class").GetString();
                int code = glyph.GetProperty("unicode_decimal").GetInt32();
                if (!string.IsNullOrEmpty(name) && code > 0)
                {
                    yield return (name, ((char)code).ToString());
                }
            }
        }

        /// <summary>按图标名取 iconfont 字形文本；未注册或非字体图标返回空字符串（供 PackIcon 等使用）。</summary>
        public static string GetGlyph(string iconKey)
        {
            return Icons.TryGetValue(NormalizeGlyphKey(iconKey), out IconDefinition? definition)
                ? definition.Glyph ?? string.Empty
                : string.Empty;
        }

        private static FontFamily CreateFontFamily()
        {
            string fontPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Resources", "Ico", "iconfont.ttf");
            if (System.IO.File.Exists(fontPath))
            {
                return new FontFamily(new Uri(fontPath).AbsoluteUri + "#iconfont");
            }

            return new FontFamily("pack://application:,,,/WpfApp;component/Resources/Ico/#iconfont");
        }

        public static FrameworkElement Create(string iconKey, Brush strokeBrush, double size = 18)
        {
            // 「glyph:名称」为旧键格式，仍兼容；未注册的图标名返回等尺寸空占位。
            if (!Icons.TryGetValue(NormalizeGlyphKey(iconKey), out IconDefinition? definition))
            {
                return new Border
                {
                    Width = size,
                    Height = size
                };
            }

            if (definition.Glyph is not null)
            {
                return new TextBlock
                {
                    FontFamily = Font,
                    FontSize = size,
                    Width = size,
                    Height = size,
                    Text = definition.Glyph,
                    TextAlignment = TextAlignment.Center,
                    Foreground = strokeBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
            }

            Canvas canvas = new Canvas
            {
                Width = 24,
                Height = 24
            };

            foreach (string pathData in definition.Paths ?? [])
            {
                canvas.Children.Add(CreatePath(Geometry.Parse(pathData), strokeBrush));
            }

            foreach (RectSpec rectangle in definition.Rectangles ?? [])
            {
                canvas.Children.Add(CreatePath(
                    new RectangleGeometry(new Rect(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height), rectangle.Radius, rectangle.Radius),
                    strokeBrush));
            }

            foreach (CircleSpec circle in definition.Circles ?? [])
            {
                canvas.Children.Add(CreatePath(new EllipseGeometry(new Point(circle.CenterX, circle.CenterY), circle.Radius, circle.Radius), strokeBrush));
            }

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas
            };
        }

        /// <summary>兼容旧的「glyph:名称」图标键格式。</summary>
        private static string NormalizeGlyphKey(string iconKey)
        {
            const string prefix = "glyph:";
            return iconKey.StartsWith(prefix, StringComparison.Ordinal) ? iconKey[prefix.Length..] : iconKey;
        }

        private static Path CreatePath(Geometry geometry, Brush strokeBrush)
        {
            return new Path
            {
                Data = geometry,
                Stroke = strokeBrush,
                StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                SnapsToDevicePixels = true
            };
        }

        /// <summary>图标定义：Glyph（iconfont 码位）与矢量形状（Paths/Rectangles/Circles）二选一。</summary>
        private sealed record IconDefinition(
            string? Glyph = null,
            IReadOnlyList<string>? Paths = null,
            IReadOnlyList<RectSpec>? Rectangles = null,
            IReadOnlyList<CircleSpec>? Circles = null);

        private sealed record RectSpec(double X, double Y, double Width, double Height, double Radius);

        private sealed record CircleSpec(double CenterX, double CenterY, double Radius);
    }
}
