using ControlLibrary;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TestProject
{
    /// <summary>
    /// IconFactory 注册表回归测试：验证 iconfont.json 自动注册、常量契约校验与分发行为。
    /// </summary>
    [TestFixture]
    public class IconFactoryTests
    {
        [Test]
        public void GetGlyph_RegisteredFontIcon_ReturnsGlyph()
        {
            // 触发静态构造（json 解析 + 常量契约校验）。
            string glyph = IconFactory.GetGlyph(IconFactory.Home);

            Assert.That(glyph, Is.Not.Empty, "home 应从 iconfont.json 注册字形");
        }

        [Test]
        public void GetGlyph_AllFontConstants_Registered()
        {
            string[] names =
            [
                IconFactory.Home, IconFactory.Preview, IconFactory.WorkstationInfo, IconFactory.Mes,
                IconFactory.Api, IconFactory.Structure, IconFactory.Message, IconFactory.Device,
                IconFactory.Throughput, IconFactory.Protocol, IconFactory.Business,
                IconFactory.BusinessConfig, IconFactory.Scheme, IconFactory.Lua, IconFactory.Data,
                IconFactory.TestData, IconFactory.InteractionData, IconFactory.DataSource,
                IconFactory.User, IconFactory.Account, IconFactory.Permission, IconFactory.Settings,
                IconFactory.PaginationPrevious, IconFactory.PaginationNext, IconFactory.PaginationLast
            ];

            foreach (string name in names)
            {
                Assert.That(IconFactory.GetGlyph(name), Is.Not.Empty, $"{name} 应有对应字形");
            }
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void Create_FontIcon_ReturnsTextBlockWithGlyph()
        {
            FrameworkElement icon = IconFactory.Create(IconFactory.Home, Brushes.Black, 18);

            Assert.That(icon, Is.InstanceOf<TextBlock>());
            Assert.That(((TextBlock)icon).Text, Is.Not.Empty);
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void Create_VectorIcon_ReturnsViewbox()
        {
            FrameworkElement icon = IconFactory.Create(IconFactory.Search, Brushes.Black, 18);

            Assert.That(icon, Is.InstanceOf<System.Windows.Controls.Viewbox>());
        }

        [Test]
        public void GetGlyph_UnknownName_ReturnsEmpty()
        {
            Assert.That(IconFactory.GetGlyph("__not_exist__"), Is.Empty);
        }

        [Test]
        public void GetGlyph_LegacyGlyphPrefix_StillResolved()
        {
            // 旧键格式「glyph:名称」兼容。
            Assert.That(IconFactory.GetGlyph("glyph:home"), Is.EqualTo(IconFactory.GetGlyph(IconFactory.Home)));
        }
    }
}
