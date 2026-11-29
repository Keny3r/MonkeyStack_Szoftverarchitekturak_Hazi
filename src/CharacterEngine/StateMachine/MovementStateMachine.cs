namespace CharacterEngine.StateMachine;

using CharacterEngine.Physics;
using MonkeyStack.Core.Character;

/// <summary>
/// A karakter mozgási állapotgépe (docs/mvc_architecture.md, állapotdiagram).
/// Kezeli a Falling, Idle, Walking és Dragging állapotok közötti átmeneteket és a nézési irányt. A talajon a karakter
/// tétlenkedik, véletlen irányba elindul, majd egy véletlen hosszú séta után újra megáll (Walking → Idle). Az akciók
/// a <see cref="Directive"/>-vel ideiglenesen átvehetik a talajon töltött állapotok irányítását.
/// Az időt nem a rendszerórából, hanem a lépések <see cref="MovementInput.DeltaTime"/>-jainak összegéből méri, így a
/// viselkedése tesztben is valós várakozás nélkül ellenőrizhető.
/// </summary>
/// <remarks>
/// Egy lépésben legfeljebb egy állapotváltás történik: a váltás utáni állapot viselkedése a következő lépésben indul
/// (pl. a platform eltűnése után a karakter a következő lépésben kezd esni). 60 FPS mellett ez ~16 ms késés.
/// </remarks>
public class MovementStateMachine : IMovementStateMachine
{
    private readonly IPhysicsEngine _physics;
    private readonly Func<bool> _chooseFacingLeft;
    private readonly Func<TimeSpan> _chooseWalkDuration;
    private MovementDirective _directive = MovementDirective.Free;

    /// <summary>A függőleges sebesség (pixel / másodperc, lefelé pozitív). Belső állapot, csak esés közben nem nulla.</summary>
    private double _velocityY;

    /// <summary>Mióta tétlen a karakter (az Idle → Walking átmenethez). Minden landoláskor nullázódik.</summary>
    private TimeSpan _idleElapsed;

    /// <summary>Mióta sétál a karakter (a Walking → Idle átmenethez). Minden séta indulásakor nullázódik.</summary>
    private TimeSpan _walkElapsed;

    /// <summary>Az aktuális séta hossza; ennyi séta után a karakter megáll (Walking → Idle).</summary>
    private TimeSpan _walkDuration;

    /// <summary>Le volt-e nyomva az egérgomb az előző lépésben (a lenyomás pillanatának felismeréséhez).</summary>
    private bool _wasMouseDown;

    /// <summary>A talppont és a kurzor távolsága a megragadás pillanatában; húzás közben ezt tartjuk.</summary>
    private double _grabOffsetX;

    /// <inheritdoc cref="_grabOffsetX"/>
    private double _grabOffsetY;

    /// <param name="physics">A fizikai számításokat végző motor.</param>
    /// <param name="chooseFacingLeft">
    /// Az Idle → Walking átmenet véletlen kezdőiránya: igaz esetén balra indul. Alapértelmezetten egyenletes véletlen;
    /// a tesztek rögzített értéket adhatnak meg.
    /// </param>
    /// <param name="chooseWalkDuration">
    /// Egy séta hossza, amely után a karakter megáll. Alapértelmezetten egyenletes véletlen a
    /// <see cref="CharacterPhysicsModel.MinWalkDuration"/> – <see cref="CharacterPhysicsModel.MaxWalkDuration"/> tartományban;
    /// a tesztek rögzített értéket adhatnak meg.
    /// </param>
    public MovementStateMachine(IPhysicsEngine physics, Func<bool>? chooseFacingLeft = null, Func<TimeSpan>? chooseWalkDuration = null)
    {
        _physics = physics ?? throw new ArgumentNullException(nameof(physics));
        _chooseFacingLeft = chooseFacingLeft ?? (static () => Random.Shared.Next(2) == 0);
        _chooseWalkDuration = chooseWalkDuration ?? RandomWalkDuration;
    }

    /// <summary>Ennyi pixelen belül a karakter elérte a <see cref="MovementDirectiveKind.GoTo"/> célját.</summary>
    private const double TargetTolerance = 0.5;

    /// <summary>
    /// Egyenletes véletlen sétahossz a <see cref="CharacterPhysicsModel.MinWalkDuration"/> –
    /// <see cref="CharacterPhysicsModel.MaxWalkDuration"/> tartományban.
    /// </summary>
    public static TimeSpan RandomWalkDuration()
    {
        var min = CharacterPhysicsModel.MinWalkDuration;
        var max = CharacterPhysicsModel.MaxWalkDuration;
        return min + ((max - min) * Random.Shared.NextDouble());
    }

    public double X { get; private set; }

    public double Y { get; private set; }

    public MovementState State { get; private set; } = MovementState.Falling;

    public bool IsFacingLeft { get; private set; }

    public MovementDirective Directive
    {
        get => _directive;
        set
        {
            // Az utasítás végén (pl. egy akció után) a karakter tétlenként folytatja: a teljes Idle idő után indul el.
            if (value.Kind == MovementDirectiveKind.Free && _directive.Kind != MovementDirectiveKind.Free)
            {
                _idleElapsed = TimeSpan.Zero;
            }

            _directive = value;
            IsAtTarget = false;
        }
    }

    public bool IsAtTarget { get; private set; }

    public void SetPosition(double x, double y)
    {
        X = x;
        Y = y;
        StartFalling();
    }

    public void Step(MovementInput input)
    {
        ArgumentNullException.ThrowIfNull(input.Platforms);

        TimeSpan deltaTime = ClampDeltaTime(input.DeltaTime);

        // Megragadás bármelyik állapotból (docs/mvc_architecture.md, "Megragadás"), ezért a switch előtt.
        bool pressedNow = input.IsMouseDown && !_wasMouseDown;
        _wasMouseDown = input.IsMouseDown;
        if (State != MovementState.Dragging && pressedNow && IsCursorOnCharacter(input))
        {
            StartDragging(input.CursorX, input.CursorY);
            return;
        }

        switch (State)
        {
            case MovementState.Falling:
                StepFalling(deltaTime, input.Platforms);
                break;

            case MovementState.Idle:
                StepIdle(deltaTime, input.Platforms);
                break;

            case MovementState.Walking:
                StepWalking(deltaTime, input.Platforms);
                break;

            case MovementState.Dragging:
                StepDragging(input);
                break;
        }
    }

    private TimeSpan ClampDeltaTime(TimeSpan deltaTime)
    {
        if (deltaTime <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        TimeSpan max = _physics.Settings.MaxDeltaTime;
        return deltaTime > max ? max : deltaTime;
    }

    private void StepFalling(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms)
    {
        // Még nincs platform-adat (indulás előtt, standalone futás): helyben marad, különben kiesne a képernyőről, és
        // a később érkező platformok mind fölötte lennének.
        if (platforms.Count == 0)
        {
            return;
        }

        // A tálca alá vagy a monitorokon kívülre húzott karakter alatt nincs semmi, ezért örökre esne: a talajra tesszük.
        if (_physics.FindFallbackGround(X, Y, platforms) is { } ground)
        {
            X = Math.Clamp(X, ground.LeftX, ground.RightX);
            Land(ground);
            return;
        }

        double previousY = Y;
        var (newY, newVelocity) = _physics.ApplyGravity(Y, _velocityY, deltaTime);

        var landing = _physics.FindLandingPlatform(X, previousY, newY, platforms);
        if (landing is { } platform)
        {
            Land(platform);
            return;
        }

        Y = newY;
        _velocityY = newVelocity;
    }

    private void StepIdle(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms)
    {
        // Előbb az alátámasztás: ha az ablakot elmozdították vagy bezárták alóla, az időzítőtől függetlenül leesik.
        if (!TryStayOnPlatform(platforms, out _))
        {
            return;
        }

        switch (_directive.Kind)
        {
            case MovementDirectiveKind.Hold:
                return;

            case MovementDirectiveKind.GoTo:
                StepGoTo(deltaTime, platforms);
                return;
        }

        _idleElapsed += deltaTime;
        if (_idleElapsed >= CharacterPhysicsModel.IdleDuration)
        {
            IsFacingLeft = _chooseFacingLeft();
            _walkElapsed = TimeSpan.Zero;
            _walkDuration = _chooseWalkDuration();
            State = MovementState.Walking;
        }
    }

    private void StepWalking(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms)
    {
        // Mint Idle-ben: ha az ablakot elmozdították, bezárták vagy egy másik ablak kitakarta a karakter alatti részt, leesik.
        if (!TryStayOnPlatform(platforms, out var platform))
        {
            return;
        }

        switch (_directive.Kind)
        {
            case MovementDirectiveKind.Hold:
                StopWalking();
                return;

            case MovementDirectiveKind.GoTo:
                StepGoTo(deltaTime, platforms);
                return;
        }

        // Egy véletlen hosszú séta után megáll, és a teljes Idle idő után újra elindul (véletlen irányba).
        _walkElapsed += deltaTime;
        if (_walkElapsed >= _walkDuration)
        {
            StopWalking();
            return;
        }

        double leftBound = platform.LeftX + CharacterPhysicsModel.PlatformEdgeMargin;
        double rightBound = platform.RightX - CharacterPhysicsModel.PlatformEdgeMargin;

        // A ráhagyásnál keskenyebb platformon nincs hová sétálni: a karakter egy helyben marad, és nem fordul meg
        // minden lépésben (docs/mvc_architecture.md, "Séta"). A platform-szolgáltató ezeket eleve kiszűri, ez csak védelem.
        if (leftBound > rightBound)
        {
            return;
        }

        double direction = IsFacingLeft ? -1.0 : 1.0;
        double newX = X + (direction * _physics.Settings.WalkSpeedPxPerSec * deltaTime.TotalSeconds);

        // A határon megfordul. Ha a karakter már a ráhagyás sávjában volt (pl. a szél közelében landolt), nem ugrik a
        // határra, hanem helyben fordul meg, és onnan sétál vissza.
        if (IsFacingLeft && newX <= leftBound)
        {
            newX = Math.Min(X, leftBound);
            IsFacingLeft = false;
        }
        else if (!IsFacingLeft && newX >= rightBound)
        {
            newX = Math.Max(X, rightBound);
            IsFacingLeft = true;
        }

        X = newX;
    }

    /// <summary>
    /// A <see cref="MovementDirectiveKind.GoTo"/> utasítás egy lépése a talajon: a cél felé sétál a platform határain belül
    /// (a célt a platformra igazítja), és ha elérte, megáll (Idle, <see cref="IsAtTarget"/>). A platform-ellenőrzést a hívó
    /// már elvégezte.
    /// </summary>
    private void StepGoTo(TimeSpan deltaTime, IReadOnlyList<PlatformSegment> platforms)
    {
        if (_physics.FindSupportingPlatform(X, Y, platforms) is not { } platform)
        {
            return;
        }

        double leftBound = platform.LeftX + CharacterPhysicsModel.PlatformEdgeMargin;
        double rightBound = platform.RightX - CharacterPhysicsModel.PlatformEdgeMargin;
        double target = leftBound <= rightBound ? Math.Clamp(_directive.TargetX, leftBound, rightBound) : X;
        double distance = target - X;
        double step = _physics.Settings.WalkSpeedPxPerSec * Math.Max(0.0, _directive.SpeedMultiplier) * deltaTime.TotalSeconds;

        if (Math.Abs(distance) <= Math.Max(step, TargetTolerance))
        {
            X = target;
            IsAtTarget = true;
            State = MovementState.Idle;
            return;
        }

        IsAtTarget = false;
        IsFacingLeft = distance < 0;
        X += Math.Sign(distance) * step;
        State = MovementState.Walking;
    }

    private void StopWalking()
    {
        _idleElapsed = TimeSpan.Zero;
        State = MovementState.Idle;
    }

    private void StepDragging(MovementInput input)
    {
        // Elengedéskor ott kezd esni, ahol elengedték, nyugalomból (a mozdulat lendületét nem viszi tovább).
        if (!input.IsMouseDown)
        {
            StartFalling();
            return;
        }

        X = input.CursorX + _grabOffsetX;
        Y = input.CursorY + _grabOffsetY;
    }

    /// <summary>
    /// Igaz, ha a kurzor a karakter befoglaló téglalapján van. Csak a lenyomás pillanatában vizsgáljuk: ha a gombot máshol
    /// nyomták le (pl. egy ablakot húznak), és a kurzor lenyomott gombbal ér a karakterre, az nem ragadja meg.
    /// </summary>
    private bool IsCursorOnCharacter(MovementInput input) =>
        _physics.HitTest(X, Y, input.CharacterWidth, input.CharacterHeight, input.CursorX, input.CursorY);

    private void StartDragging(double cursorX, double cursorY)
    {
        // A megragadási pontot megtartjuk, így a karakter nem ugrik a kurzor alá, hanem onnan húzható, ahol megfogták.
        _grabOffsetX = X - cursorX;
        _grabOffsetY = Y - cursorY;
        _velocityY = 0.0;
        State = MovementState.Dragging;
    }

    /// <summary>
    /// Ellenőrzi, hogy a karakter talpa alatt van-e még platform. Ha van, a talppontot pontosan a peremre igazítja
    /// (a tűrésen belüli, pl. fél pixeles elmozdulást követi); ha nincs, esésbe váltja a karaktert.
    /// </summary>
    /// <param name="platforms">Az aktuális platformok.</param>
    /// <param name="support">A platform, amelyen a karakter áll (csak igaz visszatérési értéknél érvényes).</param>
    /// <returns>Igaz, ha a karakter a platformon maradt.</returns>
    private bool TryStayOnPlatform(IReadOnlyList<PlatformSegment> platforms, out PlatformSegment support)
    {
        if (_physics.FindSupportingPlatform(X, Y, platforms) is { } found)
        {
            support = found;
            Y = found.Y;
            return true;
        }

        support = default;
        StartFalling();
        return false;
    }

    private void StartFalling()
    {
        _velocityY = 0.0;
        State = MovementState.Falling;
    }

    private void Land(PlatformSegment platform)
    {
        Y = platform.Y;
        _velocityY = 0.0;
        _idleElapsed = TimeSpan.Zero;
        State = MovementState.Idle;
    }
}
