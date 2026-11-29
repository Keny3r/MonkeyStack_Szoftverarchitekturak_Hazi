using System.Windows;
using CharacterEngine.Rendering;
using ConfigurationEngine;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;
using MonkeyStack.Core.Timing;

namespace CharacterEngine;

/// <summary>
/// A Karakter (Screenmate) View ablaka.
/// Az <c>App</c> a megjelenítése előtt átadja az <c>OverlayWindowHost</c>-nak, amely átlátszó, mindig legfelül lévő
/// ablakká teszi, és saját Canvast tesz bele. A kirajzolást a <c>RenderManager</c> végzi a <see cref="Renderer"/>-rel,
/// a szálbiztos pillanatképből (docs/character_engine/overlay_window.md, docs/character_engine/physics.md "Szálkezelés").
/// </summary>
public partial class MainWindow : Window
{
    public CharacterEventCoordinator Coordinator { get; }
    public ICharacterPhysicsModel Physics { get; }
    public ICharacterRenderer Renderer { get; }

    public MainWindow()
        : this(null, null, null)
    {
    }

    public MainWindow(
        CharacterEventCoordinator? coordinator,
        ICharacterPhysicsModel? physicsModel = null,
        ICharacterRenderer? renderer = null)
    {
        Coordinator = coordinator ?? new CharacterEventCoordinator(new ConfigurationService(new FrameLoop()), new OsEventNotifier());
        Physics = physicsModel ?? new CharacterPhysicsModel();
        Renderer = renderer ?? new CharacterRenderer();
        InitializeComponent();
    }
}
