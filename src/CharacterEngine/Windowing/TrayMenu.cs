namespace CharacterEngine.Windowing;

using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>
/// Tálcaikon menüvel: ezen keresztül nyitható meg a konfigurációs és az OS teszt ablak, és innen lehet kilépni.
/// Az overlay ablak nincs a tálcán és az Alt-Tab listában, és nem kap fókuszt, ezért más belépési pontja nincs az
/// alkalmazásnak. A WinForms <see cref="NotifyIcon"/> csomagolása (Wrapper Facade): a motor többi része nem látja a
/// WinForms típusokat, csak a három műveletet adja át.
/// </summary>
/// <remarks>A UI szálon kell létrehozni és eldobni.</remarks>
public sealed class TrayMenu : IDisposable
{
    public const string SettingsText = "Beállítások";
    public const string OsTestText = "OS események (teszt)";
    public const string ExitText = "Kilépés";

    public const string HintTitle = "A MonkeyStack fut";
    public const string HintText =
        "A beállítások és a kilépés a tálcaikon menüjében érhetők el (jobb klikk). "
        + "Ha nem látod az ikont, a tálca „^” nyila alatt van; onnan a tálcára húzhatod.";

    private const int IconSize = 32;

    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;

    /// <summary>A képből készített ikon natív leírója; <see cref="IntPtr.Zero"/>, ha a rendszer ikonját használjuk.</summary>
    private readonly IntPtr _ownedIconHandle;
    private readonly Icon? _ownedIcon;
    private bool _disposed;

    /// <param name="openSettings">A konfigurációs ablak megnyitása (a menüpont és az ikonra dupla kattintás is ezt hívja).</param>
    /// <param name="openOsTest">Az OS teszt (Mock) ablak megnyitása.</param>
    /// <param name="exit">Kilépés az alkalmazásból.</param>
    /// <param name="iconImagePath">
    /// Az ikon képe (pl. a karakter egy képkockája), hogy a tálcán felismerhető legyen. Ha nincs megadva, vagy nem
    /// olvasható, a Windows általános alkalmazásikonja jelenik meg.
    /// </param>
    public TrayMenu(Action openSettings, Action openOsTest, Action exit, string? iconImagePath = null)
    {
        ArgumentNullException.ThrowIfNull(openSettings);
        ArgumentNullException.ThrowIfNull(openOsTest);
        ArgumentNullException.ThrowIfNull(exit);

        _menu = new ContextMenuStrip();
        _menu.Items.Add(SettingsText, null, (_, _) => openSettings());
        _menu.Items.Add(OsTestText, null, (_, _) => openOsTest());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(ExitText, null, (_, _) => exit());

        (_ownedIcon, _ownedIconHandle) = TryCreateIcon(iconImagePath);

        _icon = new NotifyIcon
        {
            Icon = _ownedIcon ?? SystemIcons.Application,
            Text = "MonkeyStack",
            ContextMenuStrip = _menu,
            Visible = false,
        };
        _icon.DoubleClick += (_, _) => openSettings();
    }

    /// <summary>A menü (teszteléshez és bővítéshez).</summary>
    public ContextMenuStrip Menu => _menu;

    /// <summary>Látszik-e az ikon a tálcán.</summary>
    public bool IsVisible => _icon.Visible;

    /// <summary>Igaz, ha az ikon a megadott képből készült (és nem a rendszer általános ikonja).</summary>
    public bool UsesCustomIcon => _ownedIcon is not null;

    /// <summary>Megjeleníti az ikont a tálcán.</summary>
    public void Show()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _icon.Visible = true;
    }

    /// <summary>
    /// Indításkor egy Windows-értesítéssel megmutatja, hol található a menü. A Windows az új tálcaikonokat gyakran a
    /// rejtett ikonok („^”) közé teszi, és ezt programból nem lehet megváltoztatni, ezért szövegesen jelezzük.
    /// </summary>
    public void ShowStartupHint()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _icon.ShowBalloonTip(8000, HintTitle, HintText, ToolTipIcon.Info);
    }

    /// <summary>Eltávolítja az ikont a tálcáról (különben kilépés után „szellemikonként” ott maradna, amíg fölé nem visszük az egeret).</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();

        _ownedIcon?.Dispose();
        if (_ownedIconHandle != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_ownedIconHandle);
        }
    }

    /// <summary>
    /// Ikont készít egy képfájlból. Az <see cref="Icon.FromHandle"/>-dal készült ikon nem szabadítja fel a natív leírót,
    /// ezért azt külön megtartjuk, és az eldobáskor szabadítjuk fel.
    /// </summary>
    private static (Icon? Icon, IntPtr Handle) TryCreateIcon(string? imagePath)
    {
        if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
        {
            return (null, IntPtr.Zero);
        }

        try
        {
            using var source = new Bitmap(imagePath);
            using var scaled = new Bitmap(source, new Size(IconSize, IconSize));
            IntPtr handle = scaled.GetHicon();
            return (Icon.FromHandle(handle), handle);
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or OutOfMemoryException)
        {
            // Nem kép vagy sérült fájl: a rendszer ikonja is megfelel, emiatt ne álljon le az alkalmazás.
            return (null, IntPtr.Zero);
        }
    }
}
