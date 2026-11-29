namespace CharacterEngine.Tests.StateMachine;

using CharacterEngine.Physics;
using CharacterEngine.StateMachine;
using MonkeyStack.Core.Character;

/// <summary>
/// Az állapotgép a valódi <see cref="PhysicsEngine"/>-nel fut: a motor tiszta függvényei külön tesztelve vannak, egy hamis
/// motor itt csak ugyanazt a számolást írná le újra. A tesztek csak a publikus viselkedést (pozíció, állapot, irány)
/// ellenőrzik; a sebesség belső állapot, ezért az elmozdulásból következtetünk rá.
/// </summary>
public class MovementStateMachineTests
{
    private const int Precision = 9;

    // Kerek számok: nyugalomból indulva az első 0,1 s-os lépésben pontosan 10 px-t esik (100 px/s-re gyorsul),
    // a másodikban 20 px-t (200 px/s).
    private const double FirstStepFromRest = 10.0;
    private const double SecondStepFromRest = 20.0;

    private static readonly PhysicsSettings TestSettings = PhysicsSettings.Default with
    {
        GravityPxPerSec2 = 1000.0,
        MaxFallSpeedPxPerSec = 500.0,
        MaxDeltaTime = TimeSpan.FromMilliseconds(100),
        WalkSpeedPxPerSec = 120.0, // 0,1 s alatt 12 px
    };

    private const double WalkStep = 12.0;

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);

    // Az Idle → Walking átmenet 2 s, azaz pontosan 20 darab 0,1 s-os lépés (a TimeSpan egész tickekben számol).
    private static readonly int TicksUntilWalking = (int)(CharacterPhysicsModel.IdleDuration / Tick);

    private static readonly PlatformSegment Floor = new(Y: 100, LeftX: 0, RightX: 200);

    /// <summary>
    /// Nagyon mélyen lévő, nagyon széles talaj. Üres platformlistánál a karakter helyben marad, és platform nélkül a
    /// mentőháló is közbeszólna; ez fölött viszont a tesztek ideje alatt szabadon esik, és nem landol.
    /// </summary>
    private static readonly PlatformSegment DeepGround = new(Y: 100_000, LeftX: -100_000, RightX: 100_000);

    private readonly MovementStateMachine _machine;

    /// <summary>A véletlen kezdőirány helyett ezt adja az állapotgép (a tesztek állítják).</summary>
    private bool _nextFacingLeft;

    /// <summary>
    /// A véletlen sétahossz helyett ezt adja az állapotgép. Alapértelmezetten nagyon hosszú, így a séta tesztjei nem
    /// állnak meg közben; a Walking → Idle tesztek rövidebbre állítják.
    /// </summary>
    private TimeSpan _nextWalkDuration = TimeSpan.FromHours(1);

    public MovementStateMachineTests()
    {
        _machine = new MovementStateMachine(new PhysicsEngine(TestSettings), () => _nextFacingLeft, () => _nextWalkDuration);
    }

    private static MovementInput Input(TimeSpan deltaTime, params PlatformSegment[] platforms) =>
        new(deltaTime, platforms, CursorX: 0, CursorY: 0, IsMouseDown: false, CharacterWidth: 40, CharacterHeight: 60);

    /// <summary>Egy lépés a megadott egérállapottal (karakterméret: 40 x 60).</summary>
    private void StepWithMouse(double cursorX, double cursorY, bool isMouseDown, params PlatformSegment[] platforms) =>
        _machine.Step(Input(Tick, platforms) with { CursorX = cursorX, CursorY = cursorY, IsMouseDown = isMouseDown });

    /// <summary>Egy lépést tesz a mély talaj fölött, és visszaadja, mennyit mozdult lefelé a karakter.</summary>
    private double StepAndMeasureFall()
    {
        double before = _machine.Y;
        _machine.Step(Input(Tick, DeepGround));
        return _machine.Y - before;
    }

    /// <summary>A karaktert a <see cref="Floor"/> platformra teszi, és landoltatja (Idle állapotba hozza).</summary>
    private void LandOnFloor(double x = 50)
    {
        _machine.SetPosition(x, Floor.Y);
        _machine.Step(Input(Tick, Floor));
        Assert.Equal(MovementState.Idle, _machine.State);
    }

    /// <summary>
    /// A karaktert a platformra teszi, landoltatja és kivárja az Idle időt, így a megadott irányba néző Walking állapotba
    /// kerül. Az átmenet lépésében még nem mozdul, ezért az X ekkor még a megadott érték.
    /// </summary>
    private void StartWalking(double x, bool facingLeft, PlatformSegment? platform = null)
    {
        var p = platform ?? Floor;
        _nextFacingLeft = facingLeft;
        _machine.SetPosition(x, p.Y);
        StepTimes(1 + TicksUntilWalking, p);

        Assert.Equal(MovementState.Walking, _machine.State);
        Assert.Equal(x, _machine.X);
    }

    private void StepTimes(int count, params PlatformSegment[] platforms)
    {
        for (int i = 0; i < count; i++)
        {
            _machine.Step(Input(Tick, platforms));
        }
    }

    [Fact]
    public void NewMachine_StartsFallingAtOriginFacingRight()
    {
        Assert.Equal(MovementState.Falling, _machine.State);
        Assert.Equal(0.0, _machine.X);
        Assert.Equal(0.0, _machine.Y);
        Assert.False(_machine.IsFacingLeft);
    }

    // --- Falling ---

    [Fact]
    public void Falling_StartsFromRestAndAccelerates()
    {
        // Ha nem nyugalomból indulna, az első lépés többet esne; ha nem gyorsulna, a második nem lenne nagyobb.
        Assert.Equal(FirstStepFromRest, StepAndMeasureFall(), Precision);
        Assert.Equal(SecondStepFromRest, StepAndMeasureFall(), Precision);
        Assert.Equal(MovementState.Falling, _machine.State);
    }

    [Fact]
    public void Falling_ReachesPlatform_SnapsOntoItAndBecomesIdle()
    {
        _machine.SetPosition(x: 50, y: 95);
        var platform = new PlatformSegment(Y: 100, LeftX: 0, RightX: 200);

        _machine.Step(Input(Tick, platform)); // 95 → 105 lenne, de a 100-as peremen megáll

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(100.0, _machine.Y);
        Assert.Equal(50.0, _machine.X);
    }

    [Fact]
    public void Falling_PlatformNotUnderCharacter_KeepsFalling()
    {
        _machine.SetPosition(x: 300, y: 95);
        var platform = new PlatformSegment(Y: 100, LeftX: 0, RightX: 200);

        _machine.Step(Input(Tick, platform, DeepGround));

        Assert.Equal(MovementState.Falling, _machine.State);
        Assert.Equal(105.0, _machine.Y, Precision);
    }

    [Fact]
    public void Step_LongDeltaTime_IsClampedToMaxDeltaTime()
    {
        // Egy 10 másodperces akadás után is csak 0,1 s-nyit esik, nem ugrik át mindenen.
        _machine.Step(Input(TimeSpan.FromSeconds(10), DeepGround));

        Assert.Equal(FirstStepFromRest, _machine.Y, Precision);
    }

    [Fact]
    public void Step_NonPositiveDeltaTime_DoesNotMove()
    {
        _machine.SetPosition(x: 50, y: 20);

        _machine.Step(Input(TimeSpan.FromMilliseconds(-5)));

        Assert.Equal(20.0, _machine.Y);
        Assert.Equal(MovementState.Falling, _machine.State);
    }

    // --- SetPosition ---

    [Fact]
    public void SetPosition_WhileFallingFast_RestartsFallFromRest()
    {
        StepAndMeasureFall();
        StepAndMeasureFall(); // már 200 px/s-mal esik

        _machine.SetPosition(x: 10, y: 20);

        Assert.Equal(10.0, _machine.X);
        Assert.Equal(20.0, _machine.Y);
        Assert.Equal(MovementState.Falling, _machine.State);

        // Ha a sebesség megmaradt volna, ez a lépés 30 px lenne.
        Assert.Equal(FirstStepFromRest, StepAndMeasureFall(), Precision);
    }

    [Fact]
    public void SetPosition_ExactlyOnPlatform_LandsOnNextStep()
    {
        var platform = new PlatformSegment(Y: 100, LeftX: 0, RightX: 200);
        _machine.SetPosition(x: 50, y: 100);

        _machine.Step(Input(Tick, platform));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(100.0, _machine.Y);
    }

    // --- Idle ---

    [Fact]
    public void Idle_BeforeIdleDuration_StaysInPlace()
    {
        LandOnFloor(x: 50);

        StepTimes(TicksUntilWalking - 1, Floor); // 1,9 s

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(50.0, _machine.X);
        Assert.Equal(Floor.Y, _machine.Y);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Idle_AfterIdleDuration_StartsWalkingInChosenDirection(bool facingLeft)
    {
        _nextFacingLeft = facingLeft;
        LandOnFloor();

        StepTimes(TicksUntilWalking, Floor); // 2,0 s

        Assert.Equal(MovementState.Walking, _machine.State);
        Assert.Equal(facingLeft, _machine.IsFacingLeft);
    }

    [Fact]
    public void Idle_PlatformDisappears_StartsFalling()
    {
        LandOnFloor();

        _machine.Step(Input(Tick)); // az ablakot bezárták: nincs platform

        Assert.Equal(MovementState.Falling, _machine.State);
    }

    [Fact]
    public void Idle_PlatformMovedBeyondTolerance_StartsFalling()
    {
        LandOnFloor();

        _machine.Step(Input(Tick, Floor with { Y = Floor.Y + 5 })); // az ablakot 5 px-szel lejjebb húzták

        Assert.Equal(MovementState.Falling, _machine.State);
    }

    [Fact]
    public void Idle_PlatformMovedWithinTolerance_StaysIdleAndFollowsEdge()
    {
        LandOnFloor();
        var shifted = Floor with { Y = Floor.Y + 0.5 };

        _machine.Step(Input(Tick, shifted));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(shifted.Y, _machine.Y);
    }

    [Fact]
    public void Idle_FallingAgainAfterLanding_StartsFromRest()
    {
        // A landolás nullázza a sebességet: az újabb esés első lépése ugyanannyi, mint nyugalomból.
        _machine.SetPosition(x: 50, y: 0);
        StepTimes(9, Floor);                       // 0 → 100 px esés, közben gyorsul
        Assert.Equal(MovementState.Idle, _machine.State);

        _machine.Step(Input(Tick));                // eltűnik a platform → Falling

        Assert.Equal(FirstStepFromRest, StepAndMeasureFall(), Precision);
    }

    [Fact]
    public void Idle_TimerRestartsAfterEveryLanding()
    {
        var lower = new PlatformSegment(Y: 105, LeftX: 0, RightX: 200);
        LandOnFloor();
        StepTimes(TicksUntilWalking - 5, Floor);   // 1,5 s tétlenség

        _machine.Step(Input(Tick, lower));         // a felső eltűnik → Falling
        _machine.Step(Input(Tick, lower));         // 100 → 110 lenne, a 105-ös peremen landol
        Assert.Equal(MovementState.Idle, _machine.State);

        StepTimes(TicksUntilWalking - 1, lower);   // ha nem nullázódna, már rég sétálna
        Assert.Equal(MovementState.Idle, _machine.State);

        _machine.Step(Input(Tick, lower));
        Assert.Equal(MovementState.Walking, _machine.State);
    }

    // --- Walking ---
    // Floor: X 0..200, ráhagyás 10 px => a séta határai 10 és 190.

    [Theory]
    [InlineData(false, 100.0 + WalkStep)]
    [InlineData(true, 100.0 - WalkStep)]
    public void Walking_MovesInFacingDirectionAtWalkSpeed(bool facingLeft, double expectedX)
    {
        StartWalking(x: 100, facingLeft);

        _machine.Step(Input(Tick, Floor));

        Assert.Equal(expectedX, _machine.X, Precision);
        Assert.Equal(Floor.Y, _machine.Y);
        Assert.Equal(MovementState.Walking, _machine.State);
    }

    [Theory]
    [InlineData(185.0, false, 190.0)] // jobbra: 185 + 12 = 197 lenne, a 190-es határon megáll és megfordul
    [InlineData(15.0, true, 10.0)]    // balra: 15 - 12 = 3 lenne, a 10-es határon megáll és megfordul
    public void Walking_ReachesEdge_StopsAtMarginAndTurns(double startX, bool facingLeft, double expectedX)
    {
        StartWalking(startX, facingLeft);

        _machine.Step(Input(Tick, Floor));

        Assert.Equal(expectedX, _machine.X, Precision);
        Assert.Equal(!facingLeft, _machine.IsFacingLeft);
    }

    [Fact]
    public void Walking_AfterTurning_WalksBack()
    {
        StartWalking(x: 185, facingLeft: false);
        _machine.Step(Input(Tick, Floor)); // 190, megfordul

        _machine.Step(Input(Tick, Floor));

        Assert.Equal(190.0 - WalkStep, _machine.X, Precision);
        Assert.True(_machine.IsFacingLeft);
    }

    [Fact]
    public void Walking_StartedInsideEdgeMargin_TurnsInPlaceWithoutJumping()
    {
        // A szél közelében (a ráhagyás sávjában) landolt: nem ugrik a 10-es határra, hanem helyben megfordul.
        StartWalking(x: 3, facingLeft: true);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(3.0, _machine.X);
        Assert.False(_machine.IsFacingLeft);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(3.0 + WalkStep, _machine.X, Precision);
    }

    [Fact]
    public void Walking_PlatformNarrowerThanBothMargins_StaysPutWithoutFlipping()
    {
        // 15 px széles: a 2 x 10 px-es ráhagyás után nincs hová sétálni, ne forduljon minden lépésben.
        var narrow = new PlatformSegment(Y: 100, LeftX: 0, RightX: 15);
        StartWalking(x: 7, facingLeft: false, narrow);

        StepTimes(10, narrow);

        Assert.Equal(7.0, _machine.X);
        Assert.False(_machine.IsFacingLeft);
        Assert.Equal(MovementState.Walking, _machine.State);
    }

    [Fact]
    public void Walking_PlatformDisappears_StartsFalling()
    {
        StartWalking(x: 100, facingLeft: false);

        _machine.Step(Input(Tick));

        Assert.Equal(MovementState.Falling, _machine.State);
    }

    [Fact]
    public void Walking_LongWalk_StaysWithinMarginsAndKeepsTurning()
    {
        // 30 s séta: soha nem hagyja el a határokat, és oda-vissza jár (nem ragad be egy helyre).
        StartWalking(x: 100, facingLeft: false);
        int turns = 0;

        for (int i = 0; i < 300; i++)
        {
            bool before = _machine.IsFacingLeft;
            _machine.Step(Input(Tick, Floor));

            Assert.InRange(_machine.X, 10.0, 190.0);
            if (_machine.IsFacingLeft != before)
            {
                turns++;
            }
        }

        Assert.Equal(MovementState.Walking, _machine.State);
        Assert.True(turns >= 10, $"Csak {turns} fordulás történt.");
    }

    // --- Walking → Idle ---

    [Fact]
    public void Walking_AfterWalkDuration_StopsAndBecomesIdle()
    {
        _nextWalkDuration = TimeSpan.FromSeconds(1); // 10 lépés
        StartWalking(x: 100, facingLeft: false);

        StepTimes(9, Floor);
        Assert.Equal(MovementState.Walking, _machine.State);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(MovementState.Idle, _machine.State);

        // Megálláskor helyben marad.
        double x = _machine.X;
        _machine.Step(Input(Tick, Floor));
        Assert.Equal(x, _machine.X);
    }

    [Fact]
    public void Walking_AfterStopping_WaitsFullIdleDurationThenWalksAgain()
    {
        _nextWalkDuration = TimeSpan.FromSeconds(1);
        StartWalking(x: 100, facingLeft: false);
        StepTimes(10, Floor);
        Assert.Equal(MovementState.Idle, _machine.State);

        _nextFacingLeft = true;
        StepTimes(TicksUntilWalking - 1, Floor);
        Assert.Equal(MovementState.Idle, _machine.State);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(MovementState.Walking, _machine.State);
        Assert.True(_machine.IsFacingLeft);
    }

    [Fact]
    public void RandomWalkDuration_StaysWithinConfiguredRange()
    {
        for (int i = 0; i < 200; i++)
        {
            var duration = MovementStateMachine.RandomWalkDuration();
            Assert.InRange(duration, CharacterPhysicsModel.MinWalkDuration, CharacterPhysicsModel.MaxWalkDuration);
        }
    }

    // --- Utasítások (akciók) ---

    [Fact]
    public void Hold_WhileIdle_NeverStartsWalking()
    {
        LandOnFloor();
        _machine.Directive = MovementDirective.Hold;

        StepTimes(TicksUntilWalking * 3, Floor);

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(50.0, _machine.X);
    }

    [Fact]
    public void Hold_WhileWalking_StopsImmediately()
    {
        StartWalking(x: 100, facingLeft: false);
        _machine.Directive = MovementDirective.Hold;

        _machine.Step(Input(Tick, Floor));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(100.0, _machine.X);
    }

    [Fact]
    public void Hold_DoesNotPreventFalling()
    {
        LandOnFloor();
        _machine.Directive = MovementDirective.Hold;

        _machine.Step(Input(Tick));

        Assert.Equal(MovementState.Falling, _machine.State);
    }

    [Fact]
    public void Free_AfterHold_WaitsFullIdleDurationBeforeWalking()
    {
        LandOnFloor();
        _machine.Directive = MovementDirective.Hold;
        StepTimes(TicksUntilWalking * 2, Floor);

        _machine.Directive = MovementDirective.Free;
        StepTimes(TicksUntilWalking - 1, Floor);
        Assert.Equal(MovementState.Idle, _machine.State);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(MovementState.Walking, _machine.State);
    }

    [Fact]
    public void GoTo_WalksTowardsTargetWithSpeedMultiplierAndStopsThere()
    {
        LandOnFloor(x: 50);
        _machine.Directive = MovementDirective.GoTo(targetX: 110, speedMultiplier: 2.0);

        _machine.Step(Input(Tick, Floor));
        Assert.Equal(MovementState.Walking, _machine.State);
        Assert.False(_machine.IsFacingLeft);
        Assert.Equal(50 + (2 * WalkStep), _machine.X, Precision);
        Assert.False(_machine.IsAtTarget);

        StepTimes(3, Floor); // 50 + 4 * 24 = 146 lenne, de a célnál megáll
        Assert.Equal(110.0, _machine.X, Precision);
        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.True(_machine.IsAtTarget);

        // A célnál marad, nem indul el magától.
        StepTimes(TicksUntilWalking * 2, Floor);
        Assert.Equal(110.0, _machine.X, Precision);
        Assert.True(_machine.IsAtTarget);
    }

    [Fact]
    public void GoTo_TargetBeyondPlatform_StopsAtNearestReachablePoint()
    {
        LandOnFloor(x: 150);
        _machine.Directive = MovementDirective.GoTo(targetX: 1000);

        StepTimes(20, Floor);

        Assert.Equal(Floor.RightX - CharacterPhysicsModel.PlatformEdgeMargin, _machine.X, Precision);
        Assert.True(_machine.IsAtTarget);
        Assert.Equal(MovementState.Idle, _machine.State);
    }

    [Fact]
    public void GoTo_TargetOnTheLeft_FacesLeft()
    {
        LandOnFloor(x: 150);
        _machine.Directive = MovementDirective.GoTo(targetX: 100);

        _machine.Step(Input(Tick, Floor));

        Assert.True(_machine.IsFacingLeft);
        Assert.Equal(150 - WalkStep, _machine.X, Precision);
    }

    [Fact]
    public void ChangingDirective_ResetsIsAtTarget()
    {
        LandOnFloor(x: 50);
        _machine.Directive = MovementDirective.GoTo(targetX: 50);
        _machine.Step(Input(Tick, Floor));
        Assert.True(_machine.IsAtTarget);

        _machine.Directive = MovementDirective.Hold;

        Assert.False(_machine.IsAtTarget);
    }

    // --- Dragging ---
    // A karakter 40 x 60-as: talppont (X, Y) esetén a befoglaló téglalap X-20..X+20, Y-60..Y.

    /// <summary>A karaktert a megadott állapotba hozza (a Floor platformon, illetve esésnél fölötte).</summary>
    private void BringInto(MovementState state)
    {
        switch (state)
        {
            case MovementState.Falling:
                _machine.SetPosition(x: 50, y: 0);
                break;
            case MovementState.Idle:
                LandOnFloor(x: 50);
                break;
            case MovementState.Walking:
                StartWalking(x: 100, facingLeft: false);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state));
        }

        Assert.Equal(state, _machine.State);
    }

    [Theory]
    [InlineData(MovementState.Falling)]
    [InlineData(MovementState.Idle)]
    [InlineData(MovementState.Walking)]
    public void PressOnCharacter_FromAnyState_StartsDraggingWithoutMoving(MovementState from)
    {
        BringInto(from);
        double x = _machine.X;
        double y = _machine.Y;

        StepWithMouse(cursorX: x, cursorY: y - 30, isMouseDown: true, Floor);

        Assert.Equal(MovementState.Dragging, _machine.State);
        Assert.Equal(x, _machine.X);
        Assert.Equal(y, _machine.Y);
    }

    [Fact]
    public void PressOutsideCharacter_DoesNotGrab()
    {
        LandOnFloor(x: 50); // téglalap: X 30..70, Y 40..100

        StepWithMouse(cursorX: 150, cursorY: 70, isMouseDown: true, Floor);

        Assert.Equal(MovementState.Idle, _machine.State);
    }

    [Fact]
    public void ButtonPressedElsewhereThenMovedOntoCharacter_DoesNotGrab()
    {
        // Pl. a felhasználó egy ablakot húz, és közben a kurzor áthalad a karakteren: ez nem megragadás.
        LandOnFloor(x: 50);
        StepWithMouse(cursorX: 150, cursorY: 70, isMouseDown: true, Floor);

        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: true, Floor);

        Assert.Equal(MovementState.Idle, _machine.State);
    }

    [Fact]
    public void Dragging_FollowsCursorKeepingGrabPoint()
    {
        LandOnFloor(x: 50);                                     // talppont (50, 100)
        StepWithMouse(cursorX: 60, cursorY: 70, isMouseDown: true, Floor); // megfogva a talppont felett 30, jobbra 10 px-re

        StepWithMouse(cursorX: 300, cursorY: 400, isMouseDown: true, Floor);

        Assert.Equal(290.0, _machine.X, Precision);
        Assert.Equal(430.0, _machine.Y, Precision);
        Assert.Equal(MovementState.Dragging, _machine.State);
    }

    [Fact]
    public void Dragging_IgnoresGravityAndPlatforms()
    {
        // Húzás közben a levegőben is ott marad, ahol a kurzor van, és platformra sem landol.
        LandOnFloor(x: 50);
        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: true, Floor);

        for (int i = 0; i < 10; i++)
        {
            StepWithMouse(cursorX: 50, cursorY: -500, isMouseDown: true);
        }

        Assert.Equal(-470.0, _machine.Y, Precision);
        Assert.Equal(MovementState.Dragging, _machine.State);
    }

    [Fact]
    public void Release_StartsFallingFromRestWhereReleased()
    {
        LandOnFloor(x: 50);
        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: true, Floor);
        StepWithMouse(cursorX: 200, cursorY: -100, isMouseDown: true); // talppont (200, -70)

        StepWithMouse(cursorX: 200, cursorY: -100, isMouseDown: false);

        Assert.Equal(MovementState.Falling, _machine.State);
        Assert.Equal(200.0, _machine.X, Precision);
        Assert.Equal(-70.0, _machine.Y, Precision);
        Assert.Equal(FirstStepFromRest, StepAndMeasureFall(), Precision);
    }

    [Fact]
    public void AfterRelease_NewPressGrabsAgain()
    {
        LandOnFloor(x: 50);
        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: true, Floor);
        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: false, Floor); // elengedve, a peremen áll
        Assert.Equal(MovementState.Falling, _machine.State);

        StepWithMouse(cursorX: 50, cursorY: 70, isMouseDown: true, Floor);

        Assert.Equal(MovementState.Dragging, _machine.State);
    }

    // --- Üres platformlista és mentőháló ---

    private static readonly PlatformSegment Taskbar = new(Y: 1040, LeftX: 0, RightX: 1920);
    private static readonly PlatformSegment WindowEdge = new(Y: 500, LeftX: 200, RightX: 800);

    [Fact]
    public void Falling_NoPlatformDataYet_HoldsPositionUntilPlatformsArrive()
    {
        _machine.SetPosition(x: 960, y: 0);

        StepTimes(10); // pl. a platform-szolgáltató még nem adott pillanatképet

        Assert.Equal(0.0, _machine.Y);
        Assert.Equal(MovementState.Falling, _machine.State);

        _machine.Step(Input(Tick, Taskbar)); // megjöttek a platformok: innen nyugalomból esik
        Assert.Equal(FirstStepFromRest, _machine.Y, Precision);
    }

    [Fact]
    public void ReleasedBelowTaskbar_LandsOnTaskbarNotOnWindowEdge()
    {
        // A tálcára húzva és ott elengedve: a tálca tetejére kerül, az X fölötti ablakperemre nem.
        _machine.SetPosition(x: 400, y: 1060);

        _machine.Step(Input(Tick, WindowEdge, Taskbar));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(Taskbar.Y, _machine.Y);
        Assert.Equal(400.0, _machine.X);
    }

    [Fact]
    public void ReleasedOutsideMonitors_LandsOnNearestEndOfGround()
    {
        _machine.SetPosition(x: 2100, y: 300);

        _machine.Step(Input(Tick, WindowEdge, Taskbar));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(Taskbar.Y, _machine.Y);
        Assert.Equal(Taskbar.RightX, _machine.X);
    }

    [Fact]
    public void ReleasedAboveGround_FallsNormallyWithoutRescue()
    {
        // A mentőháló csak akkor szól közbe, ha alatta tényleg nincs semmi: itt az ablakperemre esik rendesen.
        _machine.SetPosition(x: 400, y: 495);

        _machine.Step(Input(Tick, WindowEdge, Taskbar));

        Assert.Equal(MovementState.Idle, _machine.State);
        Assert.Equal(WindowEdge.Y, _machine.Y);
    }
}
