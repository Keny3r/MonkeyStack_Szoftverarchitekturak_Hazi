namespace CharacterEngine.Tests.Actions;

using CharacterEngine.Actions;
using CharacterEngine.Physics;
using CharacterEngine.StateMachine;
using CharacterEngine.Tests.Fakes;
using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Configuration;
using MonkeyStack.Core.Events;

/// <summary>
/// Az akcióvezérlő a valódi állapotgéppel és fizikával fut (docs/character_engine/actions.md); az akciók és az animációk
/// hamisak. Minden lépés 0,1 s; a fázisanimációk 4 képkockásak 10 képkocka/s-mal, így egy egyszer lejátszódó fázis
/// (4 - 0,5) / 10 = 0,35 s, azaz 4 lépés.
/// </summary>
public class CharacterActionControllerTests
{
    private static readonly PhysicsSettings TestSettings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 1000.0,
        MaxFallSpeedPxPerSec = 500.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
        WalkSpeedPxPerSec = 120.0,
    };

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);
    private static readonly int TicksUntilWalking = (int)(CharacterPhysicsModel.IdleDuration / Tick);
    private const int OneShotTicks = 4;

    private static readonly PlatformSegment Floor = new(Y: 500, LeftX: 0, RightX: 1000);

    private readonly FakeActionProvider _provider = new();
    private readonly CharacterPhysicsModel _model;
    private readonly CharacterActionController _controller;
    private PlatformSegment[] _platforms = [Floor];
    private double _random;

    /// <summary>A séta hossza (alapértelmezetten nagyon hosszú, hogy a séta ne álljon meg magától a teszt közben).</summary>
    private TimeSpan _walkDuration = TimeSpan.FromHours(1);

    public CharacterActionControllerTests()
    {
        var physics = new PhysicsEngine(TestSettings);
        _model = new CharacterPhysicsModel(new MovementStateMachine(physics, () => false, () => _walkDuration));
        _controller = new CharacterActionController(_provider, physics, () => _random);
    }

    private ActionFrame Step(double cursorX = -1000, double cursorY = -1000, bool mouseDown = false)
    {
        _model.Update(Tick, _platforms, cursorX, cursorY, mouseDown, 40, 60);
        return _controller.Step(Tick, _model, _model, _platforms);
    }

    private ActionFrame StepTimes(int count)
    {
        ActionFrame frame = default;
        for (int i = 0; i < count; i++)
        {
            frame = Step();
        }

        return frame;
    }

    /// <summary>
    /// A karaktert a platform fölé teszi, és lépteti, amíg landol: a vezérlő így látja az esésből Idle-be lépést (ez már
    /// kiválthat egy medencét). A landolás lépésének eredményét adja vissza.
    /// </summary>
    private ActionFrame Land(double x = 500, PlatformSegment? platform = null)
    {
        var p = platform ?? Floor;
        _model.SetPosition(x, p.Y - 20);
        var frame = Step();
        for (int i = 0; i < 20 && _model.State == MovementState.Falling; i++)
        {
            frame = Step();
        }

        Assert.Equal(MovementState.Idle, _model.State);
        return frame;
    }

    /// <summary>Addig léptet, amíg a feltétel nem teljesül (legfeljebb <paramref name="max"/> lépés).</summary>
    private ActionFrame StepUntil(Func<ActionFrame, bool> done, int max = 200)
    {
        var frame = Step();
        for (int i = 1; i < max && !done(frame); i++)
        {
            frame = Step();
        }

        Assert.True(done(frame), "A várt állapot nem állt be.");
        return frame;
    }

    // --- Általános ---

    [Fact]
    public void WithoutActions_NothingChanges()
    {
        Land();
        var frame = StepTimes(TicksUntilWalking + 5);

        Assert.Equal(ActionFrame.None, frame);
        Assert.Equal(MovementDirective.Free, _model.Directive);
        Assert.Equal(MovementState.Walking, _model.State);
    }

    [Fact]
    public void ChanceRoll_AtOrAboveTheChance_DoesNotStart()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 40)];
        _random = 0.5; // 50 >= 40

        var frame = Land();

        Assert.Null(_controller.ActiveActionName);
        Assert.Null(frame.MovementAnimation);
    }

    [Fact]
    public void ChanceRoll_BelowTheChance_Starts()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 60)];
        _random = 0.5; // 50 < 60

        Land();

        Assert.Equal("Medence", _controller.ActiveActionName);
    }

    // --- Medence ---

    [Fact]
    public void Pool_PlaysStartLoopEndThenReleasesTheCharacter()
    {
        var pool = FakeActionProvider.Pool(chance: 100, min: 1, max: 1);
        _provider.Actions = [pool];

        var frame = Land(); // landol → Idle → indul a medence

        Assert.Same(pool.Animations[CharacterActionPhase.Start], frame.MovementAnimation);
        Assert.Equal(MovementDirectiveKind.Hold, _model.Directive.Kind);
        Assert.Contains(pool.Animations[CharacterActionPhase.Start], _provider.Restarted);

        frame = StepTimes(OneShotTicks);
        Assert.Same(pool.Animations[CharacterActionPhase.Loop], frame.MovementAnimation);

        // Az úszás 1 s, és közben helyben marad (nem indul el sétálni).
        frame = StepTimes(10);
        Assert.Same(pool.Animations[CharacterActionPhase.End], frame.MovementAnimation);
        Assert.Equal(500.0, _model.X);
        Assert.Equal(MovementState.Idle, _model.State);

        frame = StepTimes(OneShotTicks);
        Assert.Equal(ActionFrame.None, frame);
        Assert.Equal(MovementDirective.Free, _model.Directive);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void Pool_Cooldown_PreventsAnImmediateRepeat()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 100, min: 1, max: 1, cooldownSeconds: 600)];
        Land();
        StepTimes(OneShotTicks + 10 + OneShotTicks);
        Assert.Null(_controller.ActiveActionName);

        // Elindul, egy rövid séta után megáll (újra Idle-be lép), de a szünet miatt nem kezd újra medencézni.
        _walkDuration = TimeSpan.FromSeconds(0.5);
        StepUntil(_ => _model.State == MovementState.Walking);
        StepUntil(_ => _model.State == MovementState.Idle);

        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void Pool_GrabbingTheCharacter_EndsTheScene()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 100)];
        Land();
        Assert.NotNull(_controller.ActiveActionName);

        // A karakter 40 x 60-as, a talppont (500, 500): a kurzor a testén van.
        var frame = Step(cursorX: 500, cursorY: 480, mouseDown: true);

        Assert.Equal(MovementState.Dragging, _model.State);
        Assert.Null(_controller.ActiveActionName);
        Assert.Null(frame.MovementAnimation);
        Assert.Equal(MovementDirective.Free, _model.Directive);
    }

    [Fact]
    public void RemovedFromConfiguration_StopsTheRunningAction()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 100)];
        Land();

        _provider.Actions = [FakeActionProvider.Pool(chance: 100)]; // újratöltés: új példány
        var frame = Step();

        Assert.Null(_controller.ActiveActionName);
        Assert.Equal(ActionFrame.None, frame);
        Assert.Equal(MovementDirective.Free, _model.Directive);
    }

    // --- Kellék elejtése ---

    [Fact]
    public void PropDrop_SamePlatform_DropsWandersStartlesRunsBackAndPicksItUp()
    {
        var drop = FakeActionProvider.PropDrop(chance: 100, min: 4, max: 4);
        _provider.Actions = [drop];
        Land(x: 500);

        // Séta indulásakor elejti (helyben áll, amíg az elejtés tart).
        var frame = StepTimes(TicksUntilWalking);
        Assert.Same(drop.Animations[CharacterActionPhase.Drop], frame.MovementAnimation);
        Assert.Equal(MovementDirectiveKind.Hold, _model.Directive.Kind);
        Assert.Null(frame.Prop);

        // Az elejtés után a kellék a földön marad, a karakter kellék nélkül folytatja.
        frame = StepTimes(OneShotTicks);
        Assert.NotNull(frame.Prop);
        Assert.Equal((500.0, Floor.Y), (frame.Prop!.X, frame.Prop.Y));
        Assert.Same(drop.Animations[CharacterActionPhase.Prop], frame.Prop.Animation);
        Assert.Same(drop.Animations[CharacterActionPhase.EmptyIdle], frame.MovementAnimation);
        Assert.Equal(MovementDirective.Free, _model.Directive);

        // Az Idle idő után kellék nélkül sétál el.
        frame = StepUntil(f => _model.State == MovementState.Walking);
        Assert.Same(drop.Animations[CharacterActionPhase.EmptyWalking], frame.MovementAnimation);
        frame = StepTimes(3);
        Assert.NotEqual(500.0, _model.X);

        // A 4 s gondtalan idő után megrémül (helyben áll), majd a kellékért rohan.
        frame = StepUntil(f => f.MovementAnimation == drop.Animations[CharacterActionPhase.Startle]);
        Assert.Equal(MovementDirectiveKind.Hold, _model.Directive.Kind);
        frame = StepUntil(f => f.MovementAnimation == drop.Animations[CharacterActionPhase.Run]);
        Assert.Equal(MovementDirectiveKind.GoTo, _model.Directive.Kind);
        Assert.Equal(CharacterActionController.RunSpeedMultiplier, _model.Directive.SpeedMultiplier);

        // Odaér, és felveszi: a kellék eltűnik a földről.
        frame = StepUntil(f => f.MovementAnimation == drop.Animations[CharacterActionPhase.PickUp]);
        Assert.Null(frame.Prop);
        Assert.Equal(500.0, _model.X, 6);

        // A felvétel végén tétlenként folytatja.
        frame = StepTimes(OneShotTicks);
        Assert.Equal(ActionFrame.None, frame);
        Assert.Equal(MovementState.Idle, _model.State);
        Assert.Equal(MovementDirective.Free, _model.Directive);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void PropDrop_OtherPlatform_WaitsSadAtTheNearestPointUntilThePropComesDown()
    {
        var drop = FakeActionProvider.PropDrop(chance: 100, min: 1, max: 1);
        var shelf = new PlatformSegment(Y: 300, LeftX: 100, RightX: 300);
        _platforms = [Floor, shelf];
        _provider.Actions = [drop];

        // A polcon ejti el a kelléket.
        Land(x: 200, platform: shelf);
        StepTimes(TicksUntilWalking + OneShotTicks);
        Assert.Equal(MovementDirective.Free, _model.Directive);

        // A felhasználó a talajra viszi a karaktert, messze a polctól.
        Land(x: 800);

        // A gondtalan idő letelik, megrémül; a talajon a polc alatti legközelebbi pontra sétál, és ott szomorúan vár.
        var frame = StepUntil(f => f.MovementAnimation == drop.Animations[CharacterActionPhase.Sad]);
        Assert.Equal(200.0, _model.X, 6);
        frame = StepTimes(30);
        Assert.Same(drop.Animations[CharacterActionPhase.Sad], frame.MovementAnimation);
        Assert.Equal(200.0, _model.X, 6);
        Assert.NotNull(frame.Prop);
        Assert.Equal(shelf.Y, frame.Prop!.Y);

        // A polc eltűnik (az ablakot bezárják): a kellék leesik a talajra, a karakter érte rohan, és felveszi.
        _platforms = [Floor];
        frame = StepUntil(f => f.MovementAnimation == drop.Animations[CharacterActionPhase.PickUp]);

        Assert.Null(frame.Prop);
    }

    [Fact]
    public void PropDrop_WhileHeld_ShowsTheEmptyHandedDraggingAnimation()
    {
        var drop = FakeActionProvider.PropDrop(chance: 100, min: 30, max: 30);
        _provider.Actions = [drop];
        Land(x: 500);
        StepTimes(TicksUntilWalking + OneShotTicks);

        // A karakter a talppont fölött van; megfogjuk.
        var frame = Step(cursorX: _model.X, cursorY: _model.Y - 20, mouseDown: true);

        Assert.Equal(MovementState.Dragging, _model.State);
        Assert.Same(drop.Animations[CharacterActionPhase.EmptyDragging], frame.MovementAnimation);
        Assert.NotNull(frame.Prop);
    }
}

/// <summary>Az akciók forrása a tesztekhez: a lista tetszőlegesen cserélhető, az újraindításokat rögzíti.</summary>
internal sealed class FakeActionProvider : ICharacterActionProvider
{
    public IReadOnlyList<CharacterActionDefinition> Actions { get; set; } = [];

    public List<IAnimation> Restarted { get; } = [];

    public IReadOnlyList<CharacterActionDefinition> GetActions() => Actions;

    public void RestartAnimation(IAnimation animation) => Restarted.Add(animation);

    /// <summary>Metrikánként az overlay-ek, amelyeket a <see cref="GetOverlayAnimationsFor"/> ad.</summary>
    public Dictionary<Metric, IAnimation[]> MetricOverlays { get; } = [];

    public IReadOnlyCollection<IAnimation> GetOverlayAnimationsFor(Metric metric) => MetricOverlays.GetValueOrDefault(metric, []);

    public static CharacterActionDefinition Pool(double chance, int min = 5, int max = 5, int cooldownSeconds = 0) =>
        Create("Medence", CharacterActionKind.Pool, chance, min, max, cooldownSeconds);

    public static CharacterActionDefinition PropDrop(double chance, int min = 5, int max = 5, int cooldownSeconds = 0) =>
        Create("Kagyló", CharacterActionKind.PropDrop, chance, min, max, cooldownSeconds);

    public static CharacterActionDefinition Jump(double chance, int cooldownSeconds = 0) =>
        Create("Ugrás", CharacterActionKind.Jump, chance, 1, 1, cooldownSeconds);

    public static CharacterActionDefinition Sunbathe(double weight = 50, int minutes = 5, int min = 2, int max = 2, int cooldownSeconds = 0) =>
        Create("Napozás", CharacterActionKind.Sunbathe, weight, min, max, cooldownSeconds) with { InactivityMinutes = minutes };

    public static CharacterActionDefinition Hammock(double weight = 50, int minutes = 5, int min = 2, int max = 2, int cooldownSeconds = 0) =>
        Create("Függőágy", CharacterActionKind.Hammock, weight, min, max, cooldownSeconds) with { InactivityMinutes = minutes };

    private static CharacterActionDefinition Create(string name, CharacterActionKind kind, double chance, int min, int max, int cooldown) =>
        new(
            Id: (int)kind + 1,
            Name: name,
            Kind: kind,
            ChancePercent: chance,
            Cooldown: TimeSpan.FromSeconds(cooldown),
            MinDuration: TimeSpan.FromSeconds(min),
            MaxDuration: TimeSpan.FromSeconds(max),
            Animations: CharacterActionPhases.For(kind).ToDictionary(p => p, _ => (IAnimation)new FakeAnimation { FrameCount = 4 }));
}
