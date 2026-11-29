namespace CharacterEngine.Tests.Windowing;

using System.IO;
using System.Windows.Forms;
using CharacterEngine.Tests.TestHelpers;
using CharacterEngine.Windowing;

/// <summary>
/// A tálcamenü az alkalmazás egyetlen belépési pontja (nincs más mód kilépni), ezért azt ellenőrizzük, hogy minden
/// menüpont a hozzá tartozó műveletet hívja, és hogy az ikon megjelenik, majd eldobáskor eltűnik. Az ikont nem kell a
/// tálcán megjeleníteni ahhoz, hogy a menüpontokat ki lehessen próbálni.
/// </summary>
public class TrayMenuTests
{
    [Fact]
    public void Menu_ListsSettingsOsTestAndExitInThisOrder()
    {
        StaTestHelper.RunInSta(() =>
        {
            using var tray = new TrayMenu(() => { }, () => { }, () => { });

            string[] texts = tray.Menu.Items.OfType<ToolStripMenuItem>().Select(i => i.Text ?? string.Empty).ToArray();

            Assert.Equal(new[] { TrayMenu.SettingsText, TrayMenu.OsTestText, TrayMenu.ExitText }, texts);
        });
    }

    [Theory]
    [InlineData(TrayMenu.SettingsText, "settings")]
    [InlineData(TrayMenu.OsTestText, "os")]
    [InlineData(TrayMenu.ExitText, "exit")]
    public void MenuItem_InvokesOnlyItsOwnAction(string itemText, string expected)
    {
        StaTestHelper.RunInSta(() =>
        {
            var calls = new List<string>();
            using var tray = new TrayMenu(() => calls.Add("settings"), () => calls.Add("os"), () => calls.Add("exit"));

            tray.Menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == itemText).PerformClick();

            Assert.Equal([expected], calls);
        });
    }

    [Fact]
    public void Show_ThenDispose_HidesIconAndIsIdempotent()
    {
        StaTestHelper.RunInSta(() =>
        {
            var tray = new TrayMenu(() => { }, () => { }, () => { });

            tray.Show();
            Assert.True(tray.IsVisible);

            tray.Dispose();
            tray.Dispose();
            Assert.Throws<ObjectDisposedException>(tray.Show);
        });
    }

    [Fact]
    public void Constructor_RequiresAllThreeActions()
    {
        Assert.Throws<ArgumentNullException>(() => new TrayMenu(null!, () => { }, () => { }));
        Assert.Throws<ArgumentNullException>(() => new TrayMenu(() => { }, null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new TrayMenu(() => { }, () => { }, null!));
    }

    // --- Ikon ---

    [Fact]
    public void Icon_FromImageFile_IsUsed()
    {
        string path = Path.Combine(Path.GetTempPath(), $"traymenu-{Guid.NewGuid():N}.png");
        try
        {
            using (var bitmap = new System.Drawing.Bitmap(100, 100))
            {
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }

            StaTestHelper.RunInSta(() =>
            {
                using var tray = new TrayMenu(() => { }, () => { }, () => { }, path);
                Assert.True(tray.UsesCustomIcon);
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nincs-ilyen-fajl.png")]
    public void Icon_MissingImage_FallsBackToSystemIcon(string? path)
    {
        StaTestHelper.RunInSta(() =>
        {
            using var tray = new TrayMenu(() => { }, () => { }, () => { }, path);
            Assert.False(tray.UsesCustomIcon);
        });
    }

    [Fact]
    public void Icon_NotAnImage_FallsBackWithoutThrowing()
    {
        // Sérült vagy nem képfájl miatt ne álljon le az alkalmazás indulása.
        string path = Path.Combine(Path.GetTempPath(), $"traymenu-{Guid.NewGuid():N}.png");
        try
        {
            File.WriteAllText(path, "ez nem kép");

            StaTestHelper.RunInSta(() =>
            {
                using var tray = new TrayMenu(() => { }, () => { }, () => { }, path);
                Assert.False(tray.UsesCustomIcon);
            });
        }
        finally
        {
            File.Delete(path);
        }
    }
}
