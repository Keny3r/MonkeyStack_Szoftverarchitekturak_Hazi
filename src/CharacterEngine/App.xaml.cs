using System.Windows;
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

    /// <summary>A közös léptető: ennek ütemére lépnek az animációk és a Karakter fizikája.</summary>
    public FrameLoop SharedFrameLoop { get; } = new();

    public OsEventMonitorService SharedOsMonitorService { get; }
    public IConfigurationService SharedConfigurationService { get; }
    public CharacterEventCoordinator SharedCoordinator { get; }
    public ICharacterPhysicsModel SharedPhysicsModel => _physicsModel;

    /// <summary>
    /// A fizika konkrét típusként a kezdőpozíció beállításához (<see cref="CharacterPhysicsModel.SetPosition"/>).
    /// A szabály szerint indulás után csak a <see cref="RenderManager"/> éri el (docs/character_engine/physics.md, "Szálkezelés").
    /// </summary>
    private readonly CharacterPhysicsModel _physicsModel = new();

    // A Karakter View részei: az OnStartup hozza létre őket, az OnExit dobja el.
    private OverlayWindowHost? _overlayHost;
    private RenderManager? _renderManager;

    /// <summary>
    /// A Konfigurációs motor szolgáltatása konkrét típusként: a host a többi interfészét (<see cref="IPollingSettingsProvider"/>
    /// az OS motornak, <see cref="IConfigurationEditor"/> a konfigurációs ablaknak) és az eldobását is ezen keresztül éri el
    /// (Extension Interface minta, docs/configuration_engine/editor.md).
    /// </summary>
    private readonly ConfigurationService _configurationService;

    public App()
    {
        _configurationService = new ConfigurationService(SharedFrameLoop);
        SharedConfigurationService = _configurationService;
        SharedFrameLoop.Start();
        SharedOsMonitorService = new OsEventMonitorService(SharedOsEventNotifier);
        SharedCoordinator = new CharacterEventCoordinator(SharedConfigurationService, SharedOsEventNotifier);
    }

    /// <summary>
    /// A motorok indítása (Component Configurator). A koordinátor a konstruktorban már feliratkozott az OS eseményekre,
    /// ezért az OS motor kezdeti pillanatképe nem vész el (docs/os_event_engine/plan.md, 0. fejezet).
    /// </summary>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // OS motor (M8): a mintavételezést a Konfigurációs motor adja; a betöltés után a PollingSettingsChanged
        // eseménnyel újrakonfigurálja magát, ezért a sorrend a betöltéshez képest mindegy.
        SharedOsMonitorService.UsePollingSettings(_configurationService);
        SharedOsMonitorService.Start(); // a UI szál SynchronizationContext-jére küldi az eseményeket

        StartCharacterView();

        try
        {
            // A betöltés végéig a Karakter nem kap animációt; utána a ConfigurationChanged frissíti a koordinátort.
            await _configurationService.InitializeAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"A konfiguráció betöltése nem sikerült, a karakter animációk nélkül fut.\n\n{ex.Message}",
                "MonkeyStack",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// A Karakter View bekötése (docs/character_engine/overlay_window.md, "Overlay ablak"): a <see cref="MainWindow"/>-t
    /// a megjelenítése előtt az <see cref="OverlayWindowHost"/>-nak adjuk, a <see cref="RenderManager"/> pedig a közös
    /// léptető ütemére lépteti a fizikát, és a host Canvasára rajzol.
    /// </summary>
    private void StartCharacterView()
    {
        var platforms = SharedOsMonitorService.Platforms;
        var mainWindow = new MainWindow(SharedCoordinator, _physicsModel);
        _overlayHost = new OverlayWindowHost(mainWindow, platforms);

        // A kezdőpozíciót a léptetőhöz kötés előtt állítjuk be, mert utána csak a RenderManager nyúlhat a fizikához.
        // A fő monitor munkaterületének teteje, középen: innen leesik az alatta lévő ablakperemre vagy a tálcára.
        var workArea = SystemParameters.WorkArea;
        _physicsModel.SetPosition(workArea.Left + (workArea.Width / 2), workArea.Top);

        _renderManager = new RenderManager(
            _physicsModel,
            SharedCoordinator,
            mainWindow.Renderer,
            platforms,
            _overlayHost.GetInput);
        _renderManager.AttachToRendering(_overlayHost.Canvas);
        _renderManager.AttachToFrameLoop(SharedFrameLoop);

        _overlayHost.Show();
    }

    /// <summary>
    /// A motorok leállítása fordított függőségi sorrendben: előbb az ütemet adó léptető (ne fusson több ütem a
    /// leállított szolgáltatásokon), aztán a Karakter View, az OS motor (ne jöjjön több esemény a koordinátorba, amely
    /// a Konfigurációs motort kérdezi), végül a Konfigurációs motor.
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        SharedFrameLoop.Dispose();
        _renderManager?.Dispose();
        _overlayHost?.Dispose();
        SharedOsMonitorService.Dispose();
        _configurationService.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Megnyitja a Konfigurációs ablakot a közös szolgáltatással, annak <see cref="IConfigurationEditor"/> homlokzatán át.
    /// </summary>
    public ConfigurationEngine.MainWindow OpenConfigurationWindow()
    {
        var window = new ConfigurationEngine.MainWindow((IConfigurationEditor)_configurationService);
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
