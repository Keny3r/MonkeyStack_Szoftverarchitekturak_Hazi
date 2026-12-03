namespace CharacterEngine.Tests.Actions;

using CharacterEngine.Actions;
using CharacterEngine.Physics;
using CharacterEngine.StateMachine;
using MonkeyStack.Core.Character;

/// <summary>
/// Az ugrás akció (docs/character_engine/jump.md) a valódi állapotgéppel és fizikával. A hamis animációk 80 × 60-asak és
/// 4 képkockásak 10 képkocka/s-mal: felfelé legfeljebb 2,5 · 60 = 150 px-t, oldalra legfeljebb 4 · 80 = 320 px-t ugrik.
/// </summary>
public class JumpActionTests
{
    private static readonly PhysicsSettings Settings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 2000.0,
        MaxFallSpeedPxPerSec = 100_000.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
        WalkSpeedPxPerSec = 120.0,
    };

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(20);
    private static readonly PlatformSegment Floor = new(Y: 500, LeftX: 0, RightX: 1000);

    private readonly FakeActionProvider _provider = new();
    private readonly CharacterPhysicsModel _model;
    private readonly CharacterActionController _controller;
    private PlatformSegment[] _platforms = [Floor];
    private double _random;

    public JumpActionTests()
    {
        var physics = new PhysicsEngine(Settings);
        _model = new CharacterPhysicsModel(new MovementStateMachine(physics, () => false, () => TimeSpan.FromHours(1)));
        _controller = new CharacterActionController(_provider, physics, () => _random);
    }

    private ActionFrame Step(bool mouseDown = false, double cursorX = -1000, double cursorY = -1000)
    {
        _model.Update(Tick, _platforms, cursorX, cursorY, mouseDown, 40, 60);
        return _controller.Step(Tick, _model, _model, _platforms);
    }

    private ActionFrame StepUntil(Func<ActionFrame, bool> done, int max = 1000)
    {
        var frame = Step();
        for (int i = 1; i < max && !done(frame); i++)
        {
            frame = Step();
        }

        Assert.True(done(frame), "A várt állapot nem állt be.");
        return frame;
    }

    private void Land(double x, PlatformSegment platform)
    {
        _model.SetPosition(x, platform.Y - 5);
        StepUntil(_ => _model.State == MovementState.Idle);
    }

    /// <summary>Kivárja a séta indulását: ekkor dönt az ugrásról.</summary>
    private ActionFrame WaitForWalkStart() =>
        StepUntil(f => _model.State == MovementState.Walking || f.MovementAnimation is not null);

    [Fact]
    public void Jump_CrouchesFliesAndLandsOnAWindowAboveInsteadOfWalking()
    {
        var jump = FakeActionProvider.Jump(chance: 100);
        var window = new PlatformSegment(Y: 400, LeftX: 600, RightX: 800);
        _platforms = [Floor, window];
        _provider.Actions = [jump];
        Land(400, Floor);

        var frame = WaitForWalkStart();
        Assert.Same(jump.Animations[CharacterActionPhase.Start], frame.MovementAnimation);
        Assert.False(_model.IsFacingLeft);

        frame = StepUntil(f => f.MovementAnimation == jump.Animations[CharacterActionPhase.Loop]);
        Assert.True(_model.IsJumping);

        frame = StepUntil(f => f.MovementAnimation == jump.Animations[CharacterActionPhase.End]);
        Assert.Equal(window.Y, _model.Y);
        Assert.Equal(640, _model.X, 6); // a cél közelebbi szélétől fél szélességnyire (80 / 2)

        frame = StepUntil(f => f.MovementAnimation is null);
        Assert.Null(_controller.ActiveActionName);
        Assert.Equal(MovementDirective.Free, _model.Directive);
        Assert.Equal(window.Y, _model.Y);
    }

    [Fact]
    public void Jump_DownToTheTaskbar_LandsBesideTheWindow()
    {
        var jump = FakeActionProvider.Jump(chance: 100);
        var window = new PlatformSegment(Y: 300, LeftX: 400, RightX: 600);
        _platforms = [Floor, window];
        _provider.Actions = [jump];
        Land(550, window);

        WaitForWalkStart();
        StepUntil(f => f.MovementAnimation == FakeAnimationOf(jump, CharacterActionPhase.End));

        Assert.Equal(Floor.Y, _model.Y);
        Assert.Equal(640, _model.X, 6); // a kiinduló ablak jobb széle mögött, fél szélességnyire
    }

    [Fact]
    public void NoReachableTarget_WalksAsUsual()
    {
        _provider.Actions = [FakeActionProvider.Jump(chance: 100)];
        _platforms = [Floor, new PlatformSegment(Y: 300, LeftX: 450, RightX: 650)]; // 200 px-rel feljebb: túl magas
        Land(400, Floor);

        WaitForWalkStart();
        var frame = Step();

        Assert.Null(_controller.ActiveActionName);
        Assert.Null(frame.MovementAnimation);
        Assert.Equal(MovementState.Walking, _model.State);
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(500, 1)] // a 320 px-es oldaltávon túl
    public void TargetsTooNarrowOrTooFar_AreIgnored(double width, int far)
    {
        _provider.Actions = [FakeActionProvider.Jump(chance: 100)];
        double left = far == 1 ? 900 : 500;
        _platforms = [new PlatformSegment(Y: 500, LeftX: 0, RightX: 450), new PlatformSegment(Y: 450, LeftX: left, RightX: left + width)];
        Land(300, _platforms[0]);

        WaitForWalkStart();

        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void ChoosesRandomlyBetweenReachableTargets()
    {
        var jump = FakeActionProvider.Jump(chance: 100);
        var leftWindow = new PlatformSegment(Y: 420, LeftX: 100, RightX: 250);
        var rightWindow = new PlatformSegment(Y: 420, LeftX: 550, RightX: 700);
        _platforms = [Floor, leftWindow, rightWindow];
        _provider.Actions = [jump];
        _random = 0.99; // az esély (100 %) mindenképp teljesül, a célok közül a második
        Land(400, Floor);

        WaitForWalkStart();
        StepUntil(f => f.MovementAnimation == jump.Animations[CharacterActionPhase.End]);

        Assert.Equal(rightWindow.Y, _model.Y);
    }

    [Fact]
    public void GrabbedInTheAir_TheJumpEnds()
    {
        _provider.Actions = [FakeActionProvider.Jump(chance: 100)];
        _platforms = [Floor, new PlatformSegment(Y: 400, LeftX: 600, RightX: 800)];
        Land(400, Floor);
        WaitForWalkStart();
        StepUntil(_ => _model.IsJumping);

        var frame = Step(mouseDown: true, cursorX: _model.X, cursorY: _model.Y - 10);

        Assert.Equal(MovementState.Dragging, _model.State);
        Assert.Null(frame.MovementAnimation);
        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void ChanceRollFails_NoJump()
    {
        _provider.Actions = [FakeActionProvider.Jump(chance: 30)];
        _platforms = [Floor, new PlatformSegment(Y: 400, LeftX: 600, RightX: 800)];
        _random = 0.5;
        Land(400, Floor);

        WaitForWalkStart();

        Assert.Null(_controller.ActiveActionName);
    }

    [Fact]
    public void RequestedJump_IgnoresChanceAndCooldown_AndWaitsForATarget()
    {
        var jump = FakeActionProvider.Jump(chance: 0, cooldownSeconds: 600);
        var window = new PlatformSegment(Y: 420, LeftX: 600, RightX: 800);
        _platforms = [Floor];
        _provider.Actions = [jump];
        Land(400, Floor);

        Assert.True(_controller.RequestJump());
        for (int i = 0; i < 20; i++)
        {
            Assert.Null(Step().MovementAnimation); // nincs hova ugrani: vár
        }

        _platforms = [Floor, window];
        StepUntil(f => f.MovementAnimation == jump.Animations[CharacterActionPhase.End]);
        Assert.Equal(window.Y, _model.Y);
        StepUntil(f => f.MovementAnimation is null);

        // A szünetben is ugrik újra, ha kérik (most vissza a talajra).
        Assert.True(_controller.RequestJump());
        StepUntil(f => f.MovementAnimation == jump.Animations[CharacterActionPhase.End]);
        Assert.Equal(Floor.Y, _model.Y);
    }

    [Fact]
    public void RequestedJump_WithoutAJumpAction_IsRefused()
    {
        _provider.Actions = [FakeActionProvider.Pool(chance: 0)];

        Assert.False(_controller.RequestJump());
    }

    private static MonkeyStack.Core.Animation.IAnimation FakeAnimationOf(CharacterActionDefinition definition, CharacterActionPhase phase) =>
        definition.Animations[phase];
}
