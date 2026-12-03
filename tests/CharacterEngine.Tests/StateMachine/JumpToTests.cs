namespace CharacterEngine.Tests.StateMachine;

using CharacterEngine.Physics;
using CharacterEngine.StateMachine;
using MonkeyStack.Core.Character;

/// <summary>
/// A <see cref="MovementDirectiveKind.JumpTo"/> utasítás a valódi fizikával (docs/character_engine/jump.md). Kis
/// lépésekkel (10 ms) és nagy sebességkorláttal fut, hogy az ív pontosan a célba érjen.
/// </summary>
public class JumpToTests
{
    private static readonly PhysicsSettings Settings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 2000.0,
        MaxFallSpeedPxPerSec = 100_000.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
    };

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(10);
    private static readonly PlatformSegment Floor = new(Y: 500, LeftX: 0, RightX: 1000);
    private static readonly PlatformSegment Shelf = new(Y: 400, LeftX: 300, RightX: 500);

    private readonly MovementStateMachine _machine = new(new PhysicsEngine(Settings), () => false, () => TimeSpan.FromHours(1));
    private PlatformSegment[] _platforms = [Floor, Shelf];

    private void Step(bool mouseDown = false, double cursorX = -1000, double cursorY = -1000) =>
        _machine.Step(new MovementInput(Tick, _platforms, cursorX, cursorY, mouseDown, CharacterWidth: 40, CharacterHeight: 60));

    private void Land(double x, PlatformSegment platform)
    {
        _machine.SetPosition(x, platform.Y);
        Step();
        Assert.Equal(MovementState.Idle, _machine.State);
    }

    /// <summary>Lépteti, amíg el nem rugaszkodik, aztán amíg le nem ér; a lépések számát adja (repülés közben).</summary>
    private int FlyUntilLanded()
    {
        for (int i = 0; i < 200 && !_machine.IsJumping; i++)
        {
            Step();
        }

        Assert.True(_machine.IsJumping);
        int steps = 0;
        while (_machine.State == MovementState.Falling && steps < 500)
        {
            Step();
            steps++;
        }

        return steps;
    }

    [Fact]
    public void JumpTo_FacesTheTargetWaitsThenLandsOnThePlatformAbove()
    {
        _platforms = [Floor, Shelf];
        Land(700, Floor);
        _machine.Directive = MovementDirective.JumpTo(400, Shelf.Y, TimeSpan.FromMilliseconds(300));

        for (int i = 0; i < 29; i++)
        {
            Step();
        }

        Assert.Equal(700, _machine.X);
        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.True(_machine.IsFacingLeft);
        Assert.False(_machine.IsJumping);

        double highest = double.MaxValue;
        for (int i = 0; i < 200 && _machine.State != MovementState.Idle || i < 3; i++)
        {
            Step();
            highest = Math.Min(highest, _machine.Y);
        }

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(Shelf.Y, _machine.Y);
        Assert.Equal(400, _machine.X, 6);
        // A lépésenkénti gravitáció miatt a csúcs a lépés hosszával arányosan alacsonyabb (10 ms-nál néhány pixel).
        Assert.InRange(highest, Shelf.Y - MovementStateMachine.JumpClearancePx - 1, Shelf.Y - MovementStateMachine.JumpClearancePx + 6);
        Assert.False(_machine.IsJumping);

        // Landolás után nem ugrik újra, és nem is sétál el: az utasítás Hold lett.
        Assert.Equal(MovementDirective.Hold, _machine.Directive);
        for (int i = 0; i < 300; i++)
        {
            Step();
        }

        Assert.Equal((400.0, Shelf.Y), (_machine.X, _machine.Y));
    }

    [Fact]
    public void JumpDown_DoesNotLandBackOnTheStartingPlatform()
    {
        Land(480, Shelf);
        _machine.Directive = MovementDirective.JumpTo(560, Floor.Y);

        FlyUntilLanded();

        Assert.Equal((560.0, Floor.Y), (Math.Round(_machine.X, 6), _machine.Y));
        Assert.Equal(MovementState.Idle, _machine.State);
    }

    [Fact]
    public void TargetGoneDuringTheJump_LandsOnWhateverIsBelow()
    {
        Land(700, Floor);
        _machine.Directive = MovementDirective.JumpTo(400, Shelf.Y);
        for (int i = 0; i < 5; i++)
        {
            Step();
        }

        Assert.True(_machine.IsJumping);
        _platforms = [Floor];
        while (_machine.State == MovementState.Falling)
        {
            Step();
        }

        Assert.Equal(Floor.Y, _machine.Y);
        Assert.Equal(400, _machine.X, 6);
    }

    [Fact]
    public void GrabbedDuringTheJump_StopsJumping()
    {
        Land(700, Floor);
        _machine.Directive = MovementDirective.JumpTo(400, Shelf.Y);
        for (int i = 0; i < 5; i++)
        {
            Step();
        }

        Step(mouseDown: true, cursorX: _machine.X, cursorY: _machine.Y - 10);

        Assert.Equal(MovementState.Dragging, _machine.State);
        Assert.False(_machine.IsJumping);
    }
}
