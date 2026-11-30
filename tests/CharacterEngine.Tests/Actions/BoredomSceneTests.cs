namespace CharacterEngine.Tests.Actions;

using CharacterEngine.Actions;
using CharacterEngine.Physics;
using CharacterEngine.StateMachine;
using CharacterEngine.Tests.Fakes;
using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;

/// <summary>
/// Az unatkozós jelenetek (napozás, függőágy) a valódi állapotgéppel és fizikával (docs/character_engine/actions.md,
/// "Unatkozás"). Minden lépés 0,1 s; a fázisanimációk 4 képkockásak 10 képkocka/s-mal, így egy egyszer lejátszódó fázis
/// 4 lépés. A hamis animációk 80 px szélesek, így a pálmafák a talpponttól 0,47 · 80 = 37,6 px-re állnak, és a
/// lombjukkal együtt 0,59 · 80 = 47,2 px hely kell mindkét oldalon.
/// </summary>
public class BoredomSceneTests
{
    private static readonly PhysicsSettings TestSettings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 1000.0,
        MaxFallSpeedPxPerSec = 500.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
        WalkSpeedPxPerSec = 120.0,
    };

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);
    private const int OneShotTicks = 4;
    private const double PalmOffset = 37.6;

    private static readonly PlatformSegment Floor = new(Y: 500, LeftX: 0, RightX: 1000);

    private readonly FakeActionProvider _provider = new();
    private readonly CharacterPhysicsModel _model;
    private readonly CharacterActionController _controller;
    private readonly IAnimation _starfish = new FakeAnimation();
    private PlatformSegment[] _platforms = [Floor];
    private double _random;
    private int? _inactivity;

    public BoredomSceneTests()
    {
        var physics = new PhysicsEngine(TestSettings);
        _model = new CharacterPhysicsModel(new MovementStateMachine(physics, () => false, () => TimeSpan.FromHours(1)));
        _controller = new CharacterActionController(_provider, physics, () => _random);
        _provider.MetricOverlays[Metric.Inactivity] = [_starfish];
    }

    private ActionFrame Step(double cursorX = -1000, double cursorY = -1000, bool mouseDown = false)
    {
        _model.Update(Tick, _platforms, cursorX, cursorY, mouseDown, 40, 60);
        return _controller.Step(Tick, _model, _model, _platforms, _inactivity);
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

    private ActionFrame StepUntil(Func<ActionFrame, bool> done, int max = 400)
    {
        var frame = Step();
        for (int i = 1; i < max && !done(frame); i++)
        {
            frame = Step();
        }

        Assert.True(done(frame), "A várt állapot nem állt be.");
        return frame;
    }

    /// <summary>Leejti a karaktert a platformra (még nem unatkozik), és visszaadja a landolás utáni lépést.</summary>
    private void Land(double x = 500, PlatformSegment? platform = null)
    {
        var p = platform ?? Floor;
        _model.SetPosition(x, p.Y - 20);
        for (int i = 0; i < 20 && _model.State != MovementState.Idle; i++)
        {
            Step();
        }

        Assert.Equal(MovementState.Idle, _model.State);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void NotInactiveLongEnough_NoScene(int? minutes)
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(minutes: 5)];
        Land();
        _inactivity = minutes;

        var frame = StepTimes(5);

        Assert.Null(frame.MovementAnimation);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void Sunbathe_StartsWhenBored_LastsTheConfiguredTime_ThenEnds()
    {
        var sun = FakeActionProvider.Sunbathe(min: 3, max: 3, cooldownSeconds: 60);
        _provider.Actions = [sun];
        Land();
        _inactivity = 5;

        var frame = Step();
        Assert.Same(sun.Animations[CharacterActionPhase.Start], frame.MovementAnimation);
        Assert.Equal(MovementDirectiveKind.Hold, _model.Directive.Kind);

        frame = StepTimes(OneShotTicks);
        Assert.Same(sun.Animations[CharacterActionPhase.Loop], frame.MovementAnimation);

        // 3 s úszás (30 lépés), utána a vége.
        frame = StepTimes(29);
        Assert.Same(sun.Animations[CharacterActionPhase.Loop], frame.MovementAnimation);
        frame = StepUntil(f => f.MovementAnimation == sun.Animations[CharacterActionPhase.End], max: 3);

        frame = StepTimes(OneShotTicks);
        Assert.Null(frame.MovementAnimation);
        Assert.Equal(MovementDirective.Free, _model.Directive);

        // Még mindig unatkozik, de a szünet alatt nem kezd újra.
        frame = StepTimes(20);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void UserActivity_EndsTheSceneEarly()
    {
        var sun = FakeActionProvider.Sunbathe(min: 120, max: 180);
        _provider.Actions = [sun];
        Land();
        _inactivity = 7;
        StepTimes(OneShotTicks + 10);
        Assert.Equal("Napozás", _controller.ActiveActionName);

        _inactivity = 0;
        var frame = Step();

        Assert.Same(sun.Animations[CharacterActionPhase.End], frame.MovementAnimation);
        StepTimes(OneShotTicks);
        Assert.Null(_controller.ActiveActionName);
        Assert.Equal(MovementDirective.Free, _model.Directive);
    }

    [Fact]
    public void Grabbing_AbortsTheScene()
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(min: 120, max: 180)];
        Land();
        _inactivity = 10;
        StepTimes(OneShotTicks + 2);

        var frame = Step(cursorX: _model.X, cursorY: _model.Y - 20, mouseDown: true);

        Assert.Equal(MovementState.Dragging, _model.State);
        Assert.Null(frame.MovementAnimation);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void Hammock_PutsAPalmOnEachSideOfTheCharacter()
    {
        var hammock = FakeActionProvider.Hammock();
        _provider.Actions = [hammock];
        Land(x: 500);
        _inactivity = 5;

        var frame = Step();

        Assert.Same(hammock.Animations[CharacterActionPhase.Start], frame.MovementAnimation);
        Assert.NotNull(frame.Props);
        Assert.Equal(2, frame.Props!.Count);
        Assert.Equal((500 - PalmOffset, Floor.Y), (frame.Props[0].X, frame.Props[0].Y), new PointComparer());
        Assert.Equal((500 + PalmOffset, Floor.Y), (frame.Props[1].X, frame.Props[1].Y), new PointComparer());
        Assert.Same(hammock.Animations[CharacterActionPhase.LeftProp], frame.Props[0].Animation);
        Assert.Same(hammock.Animations[CharacterActionPhase.RightProp], frame.Props[1].Animation);
    }

    [Fact]
    public void Hammock_NearTheEdge_FirstWalksToWhereThePalmsFit()
    {
        var hammock = FakeActionProvider.Hammock();
        _provider.Actions = [hammock];
        Land(x: 10);
        _inactivity = 5;

        var frame = Step();
        Assert.Equal(MovementDirectiveKind.GoTo, _model.Directive.Kind);
        Assert.Null(frame.MovementAnimation);
        Assert.Null(frame.Props);

        frame = StepUntil(f => f.MovementAnimation == hammock.Animations[CharacterActionPhase.Start]);

        Assert.Equal(47.2, _model.X, 6);
        Assert.Equal(47.2 - PalmOffset, frame.Props![0].X, 6);
    }

    [Fact]
    public void Hammock_OnAPlatformTooNarrowForThePalms_IsNotChosen()
    {
        var shelf = new PlatformSegment(Y: 300, LeftX: 100, RightX: 180);
        _platforms = [Floor, shelf];
        var sun = FakeActionProvider.Sunbathe();
        var hammock = FakeActionProvider.Hammock();
        _provider.Actions = [sun, hammock];
        _random = 0.99; // a súlyok szerint a függőágy jönne
        Land(x: 140, platform: shelf);
        _inactivity = 5;

        Step();

        Assert.Equal("Napozás", _controller.ActiveActionName);
    }

    [Theory]
    [InlineData(0.2, "Napozás")]
    [InlineData(0.8, "Függőágy")]
    public void BoredomScene_IsChosenByWeight(double roll, string expected)
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(weight: 50), FakeActionProvider.Hammock(weight: 50)];
        _random = roll;
        Land();
        _inactivity = 5;

        Step();

        Assert.Equal(expected, _controller.ActiveActionName);
    }

    [Fact]
    public void ZeroWeight_IsNeverChosen()
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(weight: 0), FakeActionProvider.Hammock(weight: 50)];
        _random = 0.0;
        Land();
        _inactivity = 5;

        Step();

        Assert.Equal("Függőágy", _controller.ActiveActionName);
    }

    [Fact]
    public void BoredomOverlay_IsHiddenDuringTheSceneAndWhenIdle_ButShownWhileWalking()
    {
        var sun = FakeActionProvider.Sunbathe(min: 1, max: 1, cooldownSeconds: 600);
        _provider.Actions = [sun];
        Land();

        // Még nem unatkozik: semmi sincs elrejtve.
        Assert.Null(Step().HiddenOverlays);

        _inactivity = 5;
        var frame = Step();
        Assert.Contains(_starfish, frame.HiddenOverlays!);

        // A jelenet után (szünet) tétlenül áll: a csillag továbbra sem látszik; amikor elsétál, igen.
        frame = StepUntil(f => _controller.ActiveActionName is null && f.MovementAnimation is null);
        Assert.Equal(MovementState.Idle, _model.State);
        Assert.Contains(_starfish, frame.HiddenOverlays!);
        frame = StepUntil(f => _model.State == MovementState.Walking);
        Assert.Null(frame.HiddenOverlays);

        // A felhasználó visszatért: semmi sincs elrejtve.
        _inactivity = 0;
        Assert.Null(Step().HiddenOverlays);
    }

    [Fact]
    public void WithoutBoredomActions_TheOverlayIsNeverHidden()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 0)];
        Land();
        _inactivity = 30;

        Assert.Null(StepTimes(5).HiddenOverlays);
    }

    // --- Kért jelenet (az OS Mock View gombjai) ---

    [Theory]
    [InlineData(CharacterActionKind.Sunbathe, "Napozás")]
    [InlineData(CharacterActionKind.Hammock, "Függőágy")]
    public void RequestedScene_StartsRegardlessOfWeightThresholdAndCooldown(CharacterActionKind kind, string expected)
    {
        _provider.Actions =
        [
            FakeActionProvider.Sunbathe(weight: 0, minutes: 60, cooldownSeconds: 600),
            FakeActionProvider.Hammock(weight: 0, minutes: 60, cooldownSeconds: 600),
        ];
        Land();

        // Kétszer egymás után: a második a szünetben is elindul.
        for (int i = 0; i < 2; i++)
        {
            Assert.True(_controller.RequestBoredomScene(kind));
            _inactivity = 30;
            Step();
            Assert.Equal(expected, _controller.ActiveActionName);

            // A küszöb (60) alatti 30 perc nem szakítja meg, a visszatérés igen.
            StepTimes(OneShotTicks + 2);
            Assert.Equal(expected, _controller.ActiveActionName);
            _inactivity = 0;
            StepTimes(OneShotTicks + 1);
            Assert.Null(_controller.ActiveActionName);
        }
    }

    [Fact]
    public void RequestedScene_WaitsForTheInactivityEvent()
    {
        _provider.Actions = [FakeActionProvider.Sunbathe()];
        Land();

        Assert.True(_controller.RequestBoredomScene(CharacterActionKind.Sunbathe));
        StepTimes(5);
        Assert.Null(_controller.ActiveActionName);

        _inactivity = 30;
        Step();
        Assert.Equal("Napozás", _controller.ActiveActionName);
    }

    [Fact]
    public void RequestedScene_ReplacesTheRunningOne()
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(min: 120, max: 180), FakeActionProvider.Hammock()];
        _random = 0.0;
        Land();
        _inactivity = 30;
        StepTimes(10);
        Assert.Equal("Napozás", _controller.ActiveActionName);

        _controller.RequestBoredomScene(CharacterActionKind.Hammock);
        var frame = Step();

        Assert.Equal("Függőágy", _controller.ActiveActionName);
        Assert.Equal(2, frame.Props!.Count);
    }

    [Fact]
    public void RequestedScene_InterruptsWalkingToAPropAndStillPositionsItself()
    {
        _provider.Actions = [FakeActionProvider.PropDrop(chance: 100, min: 1, max: 1), FakeActionProvider.Hammock(weight: 0)];
        Land(x: 20);
        StepUntil(_ => _model.Directive.Kind == MovementDirectiveKind.GoTo);

        _controller.RequestBoredomScene(CharacterActionKind.Hammock);
        _inactivity = 30;
        var frame = StepUntil(f => f.Props is { Count: 2 });

        Assert.InRange(_model.X, 47.2 - 1e-6, 1000 - 47.2 + 1e-6);
        Assert.Equal(_model.X - PalmOffset, frame.Props![0].X, 6);
    }

    [Fact]
    public void RequestedScene_ThatCannotStart_Expires()
    {
        var shelf = new PlatformSegment(Y: 300, LeftX: 100, RightX: 180);
        _platforms = [Floor, shelf];
        _provider.Actions = [FakeActionProvider.Hammock(weight: 0)];
        Land(x: 140, platform: shelf);
        _inactivity = 30;

        _controller.RequestBoredomScene(CharacterActionKind.Hammock);
        StepTimes((int)(CharacterActionController.RequestLifetime / Tick) + 2);
        Land(x: 500);
        StepTimes(5);

        Assert.Null(_controller.ActiveActionName);
    }

    [Theory]
    [InlineData(CharacterActionKind.Hammock)] // nincs bekapcsolva
    [InlineData(CharacterActionKind.Pool)] // nem unatkozós
    public void Request_WithoutAMatchingBoredomAction_IsRefused(CharacterActionKind kind)
    {
        _provider.Actions = [FakeActionProvider.Sunbathe(weight: 0), FakeActionProvider.Pool(chance: 0)];
        Land();

        Assert.False(_controller.RequestBoredomScene(kind));
        _inactivity = 30;
        StepTimes(3);

        Assert.Null(_controller.ActiveActionName);
    }

    private sealed class PointComparer : IEqualityComparer<(double, double)>
    {
        public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < 1e-6 && Math.Abs(a.Item2 - b.Item2) < 1e-6;

        public int GetHashCode((double, double) obj) => 0;
    }
}
