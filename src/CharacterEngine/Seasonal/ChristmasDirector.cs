namespace CharacterEngine.Seasonal;

using CharacterEngine.StateMachine;
using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;

/// <summary>Egy lépés eredménye: a karácsonyi megjelenés, és ha a hógolyós jelenet fut, a karakter animációja helyett mutatandó.</summary>
public readonly record struct ChristmasStep(ChristmasFrame Frame, IAnimation? MovementAnimation);

/// <summary>
/// A karácsonyi mód (docs/character_engine/christmas.md). December és január között a karakteren mikulássapka van, néha
/// enyhén havazik, és a karakter néha (tétlenség kezdetén, véletlenszerűen) hógolyós jelenetbe kezd: hirtelen erősen
/// havazni kezd, a hó a lába elé hullik, gyúr egy hógolyót, és a képernyő közepe felé dobja. A hógolyó repülés közben
/// egyre nagyobb (a felhasználó felé repül), majd a képernyőn szétcsattan, a hófolt két másodpercig takar, aztán lefolyik.
/// </summary>
/// <remarks>
/// <para>
/// <b>Interceptor:</b> mint a <see cref="Actions.CharacterActionController"/>, a mozgási állapotgép elé ékelődik: a jelenet
/// alatt a <see cref="IDirectableMovement.Directive"/>-vel megállítja (előtte a képernyő közepe felé fordítja) a karaktert,
/// és a saját képsoraira cseréli az animációját. Csak akkor indul, ha más akció nem fut; ha egy akció közben átveszi a
/// karaktert, vagy a karakter esik vagy megfogják, a jelenet megszakad (a már elrepült hógolyó célba ér).
/// </para>
/// <para>
/// <b>Szálkezelés:</b> csak a <c>RenderManager</c> hívja a saját zárja alatt (a léptető szálán). Kivétel a két kérés
/// (<see cref="RequestSnowballScene"/>, <see cref="RequestSnowfall"/>): bármelyik szálról hívható, a következő lépés veszi át.
/// </para>
/// </remarks>
public sealed class ChristmasDirector : IChristmasTrigger
{
    /// <summary>Tétlenség kezdetén ennyi eséllyel kezd hógolyózni (karácsonykor).</summary>
    public const double SceneChancePercent = 8.0;

    /// <summary>Két hógolyós jelenet között legalább ennyi idő telik el (a kért jelenetre nem vonatkozik).</summary>
    public static readonly TimeSpan SceneCooldown = TimeSpan.FromMinutes(6);

    /// <summary>Ennyi idő után évül el egy kért jelenet, ha addig nem indulhatott el.</summary>
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromSeconds(30);

    internal const double TurnTimeoutSeconds = 1.5;
    internal const double TurnStepPx = 25.0;
    internal const double BlizzardSeconds = 4.0;
    internal const double KneadSeconds = 2.8;
    internal const double FlightSeconds = 0.85;
    internal const double SplatAppearSeconds = 0.18;
    internal const double SplatHoldSeconds = 2.0;
    internal const double SplatDripSeconds = 1.8;
    internal const double GroundMeltSeconds = 25.0;
    internal const double GroundSnowHeight = 9.0;
    internal const double GroundSnowHalfWidth = 150.0;

    /// <summary>A hófolt sugara a képernyő rövidebb oldalának arányában.</summary>
    internal const double SplatRadiusRatio = 0.3;

    private const int MaxFlakes = 700;
    private const int NoRequest = 0;
    private const int Requested = 1;

    private readonly PoseCatalog _catalog;
    private readonly IReadOnlyList<SnowballSceneAnimations> _scenes;
    private readonly Func<DateTime> _now;
    private readonly Func<double> _random;
    private readonly List<Flake> _flakes = [];

    private int _incomingScene;
    private int _incomingSnowfall;
    private double _sceneRequestRemaining;

    private double _clock;
    private double _sceneAvailableAt;
    private MovementState? _previousState;

    private double _nextEpisodeIn = -1.0;
    private double _episodeLength;
    private double _episodeElapsed;
    private bool _episodeRunning;
    private double _lightCarry;
    private double _heavyCarry;
    private double _heavy;

    private Stage _stage;
    private double _stageTime;
    private SnowballSceneAnimations? _sceneAnimations;
    private ScreenRect _sceneScreen;
    private int _sceneWidth = 100;
    private int _sceneHeight = 100;
    private bool _launched;
    private double _ballRadius;

    private Flight? _flight;
    private SplatRun? _splat;
    private GroundLayer? _ground;

    /// <param name="catalog">A pózok a sapkához (és ahhoz, hogy melyik karakter látszik).</param>
    /// <param name="scenes">A karakterek saját hógolyós képsorai; amelyik karakternek nincs, a saját animációival játssza.</param>
    /// <param name="now">A mai dátum (az időszakhoz); a tesztek rögzíthetik.</param>
    /// <param name="random">Egyenletes véletlen a [0, 1) tartományban; a tesztek rögzíthetik.</param>
    public ChristmasDirector(
        PoseCatalog catalog,
        IReadOnlyList<SnowballSceneAnimations>? scenes = null,
        Func<DateTime>? now = null,
        Func<double>? random = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _scenes = scenes ?? [];
        _now = now ?? (static () => DateTime.Now);
        _random = random ?? Random.Shared.NextDouble;
    }

    /// <summary>A szállított képekkel (az exe melletti vagy kicsomagolt <c>assets</c> mappából).</summary>
    public static ChristmasDirector CreateDefault(string? assetsDirectory = null)
    {
        string assets = assetsDirectory ?? System.IO.Path.Combine(AppContext.BaseDirectory, "assets");
        var kagylo = SnowballSceneAnimations.LoadKagylo(assets);
        return new ChristmasDirector(PoseCatalog.Load(assets), kagylo is null ? [] : [kagylo]);
    }

    /// <summary>Igaz, ha a dátum a karácsonyi időszakba esik: december vagy január.</summary>
    public static bool IsSeason(DateTime date) => date.Month is 12 or 1;

    /// <inheritdoc />
    public bool IsChristmasSeason => IsSeason(_now());

    /// <summary>Fut-e most a hógolyós jelenet (a karakter a jelenetben van).</summary>
    public bool IsSceneRunning => _stage != Stage.None;

    /// <inheritdoc />
    public void RequestSnowballScene() => Interlocked.Exchange(ref _incomingScene, Requested);

    /// <inheritdoc />
    public void RequestSnowfall() => Interlocked.Exchange(ref _incomingSnowfall, Requested);

    /// <summary>
    /// Egy lépés a fizikai modell és az akciók léptetése után.
    /// </summary>
    /// <param name="deltaTime">Az eltelt idő.</param>
    /// <param name="body">A karakter (pozíció, állapot, irány).</param>
    /// <param name="control">A karakter irányítása (a jelenet megállítja, és a képernyő közepe felé fordítja).</param>
    /// <param name="platforms">A felületek (a hóréteghez).</param>
    /// <param name="screens">A monitorok (a havazáshoz és a dobás céljához).</param>
    /// <param name="shownAnimation">Az animáció, amelyet a karakter e nélkül mutatna (a sapka helyéhez).</param>
    /// <param name="actionRunning">Fut-e egy akció (akkor nem indul jelenet, a futó pedig megszakad).</param>
    public ChristmasStep Step(
        TimeSpan deltaTime,
        ICharacterPhysicsModel body,
        IDirectableMovement control,
        IReadOnlyList<PlatformSegment> platforms,
        IReadOnlyList<ScreenArea> screens,
        IAnimation? shownAnimation,
        bool actionRunning)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(platforms);
        ArgumentNullException.ThrowIfNull(screens);

        double dt = Math.Clamp(deltaTime.TotalSeconds, 0.0, 0.1);
        _clock += dt;
        bool season = IsChristmasSeason;

        TakeRequests();
        StepEpisodes(dt, season);
        var sceneAnimation = StepScene(dt, body, control, platforms, screens, shownAnimation, actionRunning, season);
        StepFlight(dt);
        StepSplat(dt);
        StepGround(dt);
        StepFlakes(dt, screens);
        _previousState = body.State;

        var shown = sceneAnimation ?? shownAnimation;
        var frame = new ChristmasFrame(
            season ? PlaceHat(body, shown) : null,
            _flakes.Select(f => new Snowflake(f.X, f.Y, f.Radius, f.Opacity)).ToArray(),
            BallState(body),
            _splat is { } s ? new SplatState(s.X, s.Y, s.Radius, s.Seed, s.Appear, s.Drip) : null,
            _ground is { Height: > 0.05 } g ? new GroundSnow(g.Left, g.Right, g.Y, g.Height) : null);
        return new ChristmasStep(frame, sceneAnimation);
    }

    private void TakeRequests()
    {
        if (Interlocked.Exchange(ref _incomingScene, NoRequest) == Requested)
        {
            _sceneRequestRemaining = RequestLifetime.TotalSeconds;
        }

        if (Interlocked.Exchange(ref _incomingSnowfall, NoRequest) == Requested)
        {
            StartEpisode(60.0);
        }
    }

    // --- enyhe havazás ---------------------------------------------------------------------------------------------

    private void StepEpisodes(double dt, bool season)
    {
        if (_episodeRunning)
        {
            _episodeElapsed += dt;
            if (_episodeElapsed >= _episodeLength)
            {
                _episodeRunning = false;
                _nextEpisodeIn = season ? Between(180.0, 480.0) : -1.0;
            }

            return;
        }

        if (!season)
        {
            _nextEpisodeIn = -1.0;
            return;
        }

        if (_nextEpisodeIn < 0)
        {
            _nextEpisodeIn = Between(20.0, 60.0);
        }

        _nextEpisodeIn -= dt;
        if (_nextEpisodeIn <= 0)
        {
            StartEpisode(Between(40.0, 90.0));
        }
    }

    private void StartEpisode(double seconds)
    {
        _episodeRunning = true;
        _episodeElapsed = 0.0;
        _episodeLength = seconds;
    }

    /// <summary>Az enyhe havazás erőssége (0–1): az elején és a végén 5 másodperc alatt erősödik, illetve gyengül.</summary>
    private double LightIntensity => !_episodeRunning ? 0.0
        : Math.Clamp(Math.Min(_episodeElapsed, _episodeLength - _episodeElapsed) / 5.0, 0.0, 1.0);

    // --- hógolyós jelenet ------------------------------------------------------------------------------------------

    private IAnimation? StepScene(
        double dt,
        ICharacterPhysicsModel body,
        IDirectableMovement control,
        IReadOnlyList<PlatformSegment> platforms,
        IReadOnlyList<ScreenArea> screens,
        IAnimation? shownAnimation,
        bool actionRunning,
        bool season)
    {
        if (_sceneRequestRemaining > 0)
        {
            _sceneRequestRemaining -= dt;
        }

        if (_stage == Stage.None)
        {
            bool enteredIdle = _previousState is { } before && before != MovementState.Idle && body.State == MovementState.Idle;
            bool requested = _sceneRequestRemaining > 0;

            // A véletlen jelenet a tétlenség kezdetén indul; a kért séta közben is (a megállítás után).
            bool onGround = body.State == MovementState.Idle || (requested && body.State == MovementState.Walking);
            bool canStart = !actionRunning && platforms.Count > 0 && screens.Count > 0 && onGround &&
                            control.Directive.Kind == MovementDirectiveKind.Free;
            bool random = season && enteredIdle && _clock >= _sceneAvailableAt && _random() * 100.0 < SceneChancePercent;
            if (canStart && (requested || random))
            {
                _sceneRequestRemaining = 0;
                BeginScene(body, control, platforms, screens, shownAnimation);
            }

            return null;
        }

        bool airborne = body.State is MovementState.Falling or MovementState.Dragging;
        bool tookOver = _stage != Stage.Turning && control.Directive.Kind != MovementDirectiveKind.Hold;
        if (airborne || actionRunning || tookOver)
        {
            // Ha egy akció vette át, az övé az irányítás; különben (esés, megragadás) a karakter szabadon folytatja.
            EndScene(control, releaseControl: !actionRunning && !tookOver);
            return null;
        }

        _stageTime += dt;
        var animations = _sceneAnimations;
        switch (_stage)
        {
            case Stage.Turning:
                if (control.IsAtTarget || _stageTime >= TurnTimeoutSeconds)
                {
                    control.Directive = MovementDirective.Hold;
                    Enter(Stage.Blizzard);
                }

                return null;

            case Stage.Blizzard:
                GrowGround(dt);
                if (_stageTime >= BlizzardSeconds)
                {
                    Enter(Stage.Knead);
                    animations?.Knead.Restart();
                }

                return null;

            case Stage.Knead:
                GrowGround(dt);
                _ballRadius = _sceneWidth * (0.015 + (0.045 * Math.Clamp(_stageTime / KneadSeconds, 0.0, 1.0)));
                if (_stageTime >= KneadSeconds)
                {
                    Enter(Stage.Throw);
                    if (animations is null)
                    {
                        // A saját képsor nélküli karakter (pl. Mangó) a gyúrás végén rögtön dob.
                        Launch(BallInPaws(body));
                    }
                    else
                    {
                        animations.Throw.Restart();
                    }
                }

                return Advance(animations?.Knead, dt);

            case Stage.Throw:
                if (animations is null)
                {
                    Enter(Stage.Laugh);
                    return null;
                }

                int frame = ThrowFrame(animations);
                if (!_launched && frame >= animations.ReleaseFrame)
                {
                    Launch(PawPosition(body, animations.ThrowBall[Math.Min(animations.ReleaseFrame, animations.ThrowBall.Count - 1)]));
                }

                if (_stageTime >= ThrowSeconds(animations))
                {
                    Enter(Stage.Laugh);
                    animations.Laugh.Restart();
                }

                return Advance(animations.Throw, dt);

            case Stage.Laugh:
                if (_flight is null && _splat is null && _stageTime >= 1.0)
                {
                    EndScene(control, releaseControl: true);
                    return null;
                }

                return Advance(animations?.Laugh, dt);
        }

        return null;
    }

    private void BeginScene(
        ICharacterPhysicsModel body,
        IDirectableMovement control,
        IReadOnlyList<PlatformSegment> platforms,
        IReadOnlyList<ScreenArea> screens,
        IAnimation? shownAnimation)
    {
        var screen = screens.FirstOrDefault(s => body.X >= s.Bounds.Left && body.X < s.Bounds.Right) ?? screens[0];
        _sceneScreen = screen.WorkArea;
        _sceneWidth = shownAnimation is { } shown && shown.GetWidth() > 0 ? shown.GetWidth() : 100;
        _sceneHeight = shownAnimation is { } shownH && shownH.GetHeight() > 0 ? shownH.GetHeight() : 100;

        string? character = _catalog.Match(shownAnimation?.CurrentFrame)?.Character;
        _sceneAnimations = _scenes.FirstOrDefault(s => s.Character == character);
        if (_sceneAnimations is { } animations)
        {
            animations.Knead.SetSize(_sceneWidth, _sceneHeight);
            animations.Throw.SetSize(_sceneWidth, _sceneHeight);
            animations.Laugh.SetSize(_sceneWidth, _sceneHeight);
        }

        var ground = platforms.FirstOrDefault(p => Math.Abs(p.Y - body.Y) <= 2.0 && p.ContainsX(body.X));
        if (ground.RightX > ground.LeftX)
        {
            double left = Math.Max(ground.LeftX, body.X - GroundSnowHalfWidth);
            double right = Math.Min(ground.RightX, body.X + GroundSnowHalfWidth);
            double height = _ground is { } old && Math.Abs(old.Y - ground.Y) < 0.5 ? old.Height : 0.0;
            _ground = new GroundLayer(left, right, ground.Y) { Height = height };
        }

        _launched = false;
        _ballRadius = 0;

        // A dobás a képernyő közepe felé megy: ha a karakter háttal áll neki, előbb megfordul (néhány lépéssel arra; az
        // állapotgép csak mozgás közben fordítja meg, ezért a lépés legyen hosszabb egy képkockányi sétánál).
        double toCenter = ((_sceneScreen.Left + _sceneScreen.Right) / 2.0) - body.X;
        bool wrongWay = Math.Abs(toCenter) > 1.0 && (toCenter < 0) != body.IsFacingLeft;
        if (wrongWay)
        {
            control.Directive = MovementDirective.GoTo(body.X + (Math.Sign(toCenter) * TurnStepPx), 1.0);
            Enter(Stage.Turning);
        }
        else
        {
            control.Directive = MovementDirective.Hold;
            Enter(Stage.Blizzard);
        }
    }

    private void EndScene(IDirectableMovement control, bool releaseControl)
    {
        if (releaseControl)
        {
            control.Directive = MovementDirective.Free;
        }

        _stage = Stage.None;
        _stageTime = 0;
        _sceneAnimations = null;
        _ballRadius = 0;
        _sceneAvailableAt = _clock + SceneCooldown.TotalSeconds;
        if (_ground is { } ground)
        {
            ground.Melting = true;
        }
    }

    private void Enter(Stage stage)
    {
        _stage = stage;
        _stageTime = 0;
    }

    private static IAnimation? Advance(Animation? animation, double dt)
    {
        animation?.Update(TimeSpan.FromSeconds(dt));
        return animation;
    }

    private static double ThrowSeconds(SnowballSceneAnimations animations) =>
        animations.Throw.FrameCount / Math.Max(1.0, animations.Throw.FramesPerSecond);

    private int ThrowFrame(SnowballSceneAnimations animations) =>
        Math.Min(animations.Throw.FrameCount - 1, (int)(_stageTime * animations.Throw.FramesPerSecond));

    /// <summary>A hógolyó a karakter mancsában: gyúrás közben, és a dobás képkockáin az elengedésig.</summary>
    private SnowballState? BallState(ICharacterPhysicsModel body)
    {
        if (_flight is { } flight)
        {
            return new SnowballState(flight.X, flight.Y, flight.Radius);
        }

        if (_stage == Stage.Knead)
        {
            var (x, y) = BallInPaws(body);
            return new SnowballState(x, y, _ballRadius);
        }

        if (_stage == Stage.Throw && !_launched && _sceneAnimations is { } animations)
        {
            int frame = Math.Min(ThrowFrame(animations), animations.ThrowBall.Count - 1);
            var (x, y) = PawPosition(body, animations.ThrowBall[frame]);
            return new SnowballState(x, y, _ballRadius);
        }

        return null;
    }

    private (double X, double Y) BallInPaws(ICharacterPhysicsModel body) =>
        PawPosition(body, _sceneAnimations?.KneadBall ?? (0.66, 0.72));

    /// <summary>Egy képkockán belüli pont (0–1) a képernyőn, a karakter talppontjához és irányához igazítva.</summary>
    private (double X, double Y) PawPosition(ICharacterPhysicsModel body, (double X, double Y) point)
    {
        double left = body.X - (_sceneWidth / 2.0);
        double top = body.Y - _sceneHeight;
        double fx = body.IsFacingLeft ? 1.0 - point.X : point.X;
        return (left + (fx * _sceneWidth), top + (point.Y * _sceneHeight));
    }

    // --- hógolyó, hófolt, hóréteg ----------------------------------------------------------------------------------

    private void Launch((double X, double Y) from)
    {
        _launched = true;
        double splatRadius = Math.Min(_sceneScreen.Width, _sceneScreen.Height) * SplatRadiusRatio;
        _flight = new Flight(
            from.X,
            from.Y,
            (_sceneScreen.Left + _sceneScreen.Right) / 2.0,
            (_sceneScreen.Top + _sceneScreen.Bottom) / 2.0,
            Math.Max(2.0, _ballRadius),
            splatRadius);
        _ballRadius = 0;
    }

    private void StepFlight(double dt)
    {
        if (_flight is not { } flight)
        {
            return;
        }

        flight.Advance(dt / FlightSeconds);
        if (flight.Progress >= 1.0)
        {
            _flight = null;
            _splat = new SplatRun(flight.ToX, flight.ToY, flight.SplatRadius, (int)(_random() * int.MaxValue));
        }
    }

    private void StepSplat(double dt)
    {
        if (_splat is not { } splat)
        {
            return;
        }

        splat.Elapsed += dt;
        if (splat.Drip >= 1.0)
        {
            _splat = null;
        }
    }

    private void GrowGround(double dt)
    {
        if (_ground is { } ground)
        {
            ground.Height = Math.Min(GroundSnowHeight, ground.Height + (GroundSnowHeight / BlizzardSeconds * dt));
        }
    }

    private void StepGround(double dt)
    {
        if (_ground is not { Melting: true } ground)
        {
            return;
        }

        ground.Height -= GroundSnowHeight / GroundMeltSeconds * dt;
        if (ground.Height <= 0)
        {
            _ground = null;
        }
    }

    // --- hópelyhek -------------------------------------------------------------------------------------------------

    private void StepFlakes(double dt, IReadOnlyList<ScreenArea> screens)
    {
        double heavyTarget = _stage is Stage.Blizzard or Stage.Knead ? 1.0 : 0.0;
        _heavy = heavyTarget > _heavy ? Math.Min(heavyTarget, _heavy + (dt * 1.25)) : Math.Max(heavyTarget, _heavy - (dt * 0.35));

        if (screens.Count == 0)
        {
            _flakes.Clear();
            return;
        }

        double left = screens.Min(s => s.Bounds.Left);
        double right = screens.Max(s => s.Bounds.Right);
        double top = screens.Min(s => s.Bounds.Top);
        double bottom = screens.Max(s => s.Bounds.Bottom);

        _lightCarry += 14.0 * LightIntensity * (right - left) / 1000.0 * dt;
        while (_lightCarry >= 1.0 && _flakes.Count < MaxFlakes)
        {
            _lightCarry -= 1.0;
            _flakes.Add(NewFlake(Between(left, right), top, heavy: false));
        }

        _heavyCarry += 170.0 * _heavy * Math.Max(0.0, _sceneScreen.Width) / 1000.0 * dt;
        while (_heavyCarry >= 1.0 && _flakes.Count < MaxFlakes)
        {
            _heavyCarry -= 1.0;
            _flakes.Add(NewFlake(Between(_sceneScreen.Left, _sceneScreen.Right), _sceneScreen.Top, heavy: true));
        }

        _lightCarry = Math.Min(_lightCarry, 1.0);
        _heavyCarry = Math.Min(_heavyCarry, 1.0);

        foreach (var flake in _flakes)
        {
            flake.Step(dt);
        }

        _flakes.RemoveAll(f => f.Y - f.Radius > bottom);
    }

    private Flake NewFlake(double x, double top, bool heavy)
    {
        double radius = heavy ? Between(2.0, 4.6) : Between(1.6, 3.2);
        return new Flake(
            x,
            top - radius - Between(0.0, 30.0),
            radius,
            heavy ? Between(140.0, 260.0) : Between(35.0, 75.0),
            heavy ? Between(10.0, 30.0) : Between(8.0, 22.0),
            Between(0.3, 0.8),
            Between(0.0, Math.PI * 2),
            heavy ? Between(0.8, 1.0) : Between(0.7, 1.0));
    }

    private double Between(double min, double max) => min + ((max - min) * _random());

    // --- sapka -----------------------------------------------------------------------------------------------------

    private HatPlacement? PlaceHat(ICharacterPhysicsModel body, IAnimation? shown)
    {
        if (_catalog.Hat is not { } hat || shown is null || _catalog.Match(shown.CurrentFrame)?.Hat is not { } anchor)
        {
            return null;
        }

        int width = shown.GetWidth() > 0 ? shown.GetWidth() : 100;
        int height = shown.GetHeight() > 0 ? shown.GetHeight() : 100;
        double left = body.X - (width / 2.0);
        double top = body.Y - height;
        double ax = body.IsFacingLeft ? 1.0 - anchor.X : anchor.X;
        double size = hat.Size * anchor.Scale * width / 100.0;
        return new HatPlacement(
            hat.Image,
            left + (ax * width),
            top + (anchor.Y * height),
            size,
            hat.PivotX / hat.Size,
            hat.PivotY / hat.Size,
            body.IsFacingLeft ? -anchor.Angle : anchor.Angle,
            body.IsFacingLeft);
    }

    private enum Stage
    {
        None,
        Turning,
        Blizzard,
        Knead,
        Throw,
        Laugh,
    }

    private sealed class Flake(
        double x, double y, double radius, double speed, double sway, double frequency, double phase, double opacity)
    {
        private readonly double _baseX = x;
        private double _phase = phase;

        public double X { get; private set; } = x;

        public double Y { get; private set; } = y;

        public double Radius { get; } = radius;

        public double Opacity { get; } = opacity;

        public void Step(double dt)
        {
            Y += speed * dt;
            _phase += frequency * 2 * Math.PI * dt;
            X = _baseX + (Math.Sin(_phase) * sway);
        }
    }

    /// <summary>
    /// A repülő hógolyó: a kezdőpontból a cél felé ível, és perspektivikusan nő (a sugara 1/(1 − k·t) szerint), mintha a
    /// néző felé repülne; a végén akkora, hogy a hófolt (<paramref name="SplatRadius"/>) negyede legyen.
    /// </summary>
    private sealed class Flight(double fromX, double fromY, double toX, double toY, double startRadius, double splatRadius)
    {
        public double ToX { get; } = toX;

        public double ToY { get; } = toY;

        public double SplatRadius { get; } = splatRadius;

        public double Progress { get; private set; }

        public double X => fromX + ((ToX - fromX) * Progress);

        public double Y
        {
            get
            {
                double arc = Math.Min(160.0, Math.Abs(ToX - fromX) * 0.25);
                return fromY + ((ToY - fromY) * Progress) - (Math.Sin(Math.PI * Progress) * arc);
            }
        }

        public double Radius
        {
            get
            {
                double end = Math.Max(startRadius, SplatRadius * 0.25);
                double k = 1.0 - (startRadius / end);
                return startRadius / (1.0 - (k * Progress));
            }
        }

        public void Advance(double amount) => Progress = Math.Min(1.0, Progress + amount);
    }

    private sealed class SplatRun(double x, double y, double radius, int seed)
    {
        public double X { get; } = x;

        public double Y { get; } = y;

        public double Radius { get; } = radius;

        public int Seed { get; } = seed;

        public double Elapsed { get; set; }

        public double Appear => Math.Clamp(Elapsed / SplatAppearSeconds, 0.0, 1.0);

        public double Drip => Math.Clamp((Elapsed - SplatAppearSeconds - SplatHoldSeconds) / SplatDripSeconds, 0.0, 1.0);
    }

    private sealed class GroundLayer(double left, double right, double y)
    {
        public double Left { get; } = left;

        public double Right { get; } = right;

        public double Y { get; } = y;

        public double Height { get; set; }

        public bool Melting { get; set; }
    }
}
