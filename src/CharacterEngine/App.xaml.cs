using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using CharacterEngine.Actions;
using CharacterEngine.Rendering;
using CharacterEngine.Windowing;
using ConfigurationEngine;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Configuration;
using MonkeyStack.Core.Events;
using MonkeyStack.Core.Timing;
using OsEventEngine;

namespace CharacterEngine;

/// <summary>
/// A közös memóriában futó alkalmazás összekapcsolási pontja (Component Configurator minta).
/// Egyetlen közös memóriatérben példányosítja a Modell réteg objektumait (OsEventNotifier,
/// ConfigurationService, CharacterEventCoordinator, CharacterPhysicsModel), így minden ablak
/// (Karakter View, Config View, OS Mock View) ugyanazokon az élő objektumpéldányokon osztozik.
/// </summary>
public partial class App : Application
{
    public OsEventNotifier SharedOsEventNotifier { get; } = new();

    /// <summary>A közös léptető: ennek ütemére lépnek az animációk (és később a Karakter fizikája is).</summary>
    public FrameLoop SharedFrameLoop { get; } = new();

    public OsEventMonitorService SharedOsMonitorService { get; }
    public IConfigurationService SharedConfigurationService { get; }
    public CharacterEventCoordinator SharedCoordinator { get; }
    public ICharacterPhysicsModel SharedPhysicsModel { get; } = new CharacterPhysicsModel();

    /// <summary>
    /// A karakter akcióinak vezérlője a közös konfigurációval; a <c>RenderManager</c>-nek kell átadni
    /// (docs/character_engine/actions.md).
    /// </summary>
    public CharacterActionController SharedActionController { get; }

    private OverlayWindowHost? _overlay;
    private RenderManager? _renderManager;

    public App()
    {
        var configurationService = new ConfigurationService(SharedFrameLoop);
        SharedConfigurationService = configurationService;

        // A tárolt konfiguráció betöltése (a konstruktor nem végez I/O-t). Enélkül a karakternek a következő mentésig
        // nincs se animációja, se akciója. Elkészültekor a ConfigurationChanged frissíti a koordinátort.
        _ = configurationService.InitializeAsync().ContinueWith(
            t => Trace.TraceError($"A konfiguráció betöltése nem sikerült: {t.Exception}"),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
        SharedFrameLoop.Start();
        SharedOsMonitorService = new OsEventMonitorService(SharedOsEventNotifier);
        SharedCoordinator = new CharacterEventCoordinator(SharedConfigurationService, SharedOsEventNotifier);
        SharedActionController = new CharacterActionController((ICharacterActionProvider)SharedConfigurationService);
    }

    /// <summary>
    /// Ideiglenes bekötés (feat/kagylo-otter, a Karakter motor integrációs PR-jéig): a <see cref="MainWindow"/> az
    /// átlátszó overlay ablak (<see cref="OverlayWindowHost"/>), a <see cref="RenderManager"/> a közös léptetőre lép, a
    /// platformokat és az inaktivitást az OS motor adja. A karakteren jobb kattintással nyílik a menü (Beállítások, OS
    /// ablak, Kilépés). Leírás: docs/character_engine/actions.md, "Kipróbálás".
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new MainWindow(SharedCoordinator, SharedPhysicsModel);
        var platforms = SharedOsMonitorService.Platforms;
        _overlay = new OverlayWindowHost(window, platforms);

        // A képernyő közepe fölül: innen esik le az első felületre. A léptető bekötése előtt szabad (physics.md).
        var area = SystemParameters.WorkArea;
        if (SharedPhysicsModel is CharacterPhysicsModel model)
        {
            model.SetPosition(area.Left + (area.Width / 2), area.Top + 50);
        }

        _renderManager = new RenderManager(
            SharedPhysicsModel,
            SharedCoordinator,
            window.Renderer,
            platforms,
            _overlay.GetInput,
            SharedActionController);
        _renderManager.AttachToRendering(_overlay.Canvas);
        _renderManager.AttachToFrameLoop(SharedFrameLoop);
        _overlay.Canvas.ContextMenu = CreateMenu();

        SharedOsMonitorService.Start();
        _overlay.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _renderManager?.Dispose();
        _overlay?.Dispose();
        SharedOsMonitorService.Dispose();
        SharedFrameLoop.Dispose();
        base.OnExit(e);
    }

    private ContextMenu CreateMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuItem("Beállítások…", () => OpenConfigurationWindow()));
        menu.Items.Add(MenuItem("OS események…", () => OpenOsEventWindow()));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("Kilépés", Shutdown));
        return menu;
    }

    private static MenuItem MenuItem(string header, Action onClick)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => onClick();
        return item;
    }

    /// <summary>
    /// Megnyitja a Konfigurációs ablakot a közös memóriabeli IConfigurationService példánnyal.
    /// </summary>
    public ConfigurationEngine.MainWindow OpenConfigurationWindow()
    {
        var window = new ConfigurationEngine.MainWindow(SharedConfigurationService);
        window.Show();
        return window;
    }

    /// <summary>
    /// Megnyitja az OS Esemény (és Mock tesztelő) ablakot a közös memóriabeli OsEventMonitorService példánnyal.
    /// </summary>
    public OsEventEngine.MainWindow OpenOsEventWindow()
    {
        var window = new OsEventEngine.MainWindow(SharedOsMonitorService);
        window.Show();
        return window;
    }
}
