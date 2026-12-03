namespace CharacterEngine.Actions;

using CharacterEngine.Physics;
using CharacterEngine.Rendering;
using CharacterEngine.StateMachine;
using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Configuration;
using MonkeyStack.Core.Events;

/// <summary>
/// Egy szimulációs lépés eredménye az akciók szempontjából: mit mutasson a karakter a mozgásanimációja helyett, hol
/// vannak a kellékek, és mely overlay-ek ne látszódjanak (docs/character_engine/actions.md).
/// </summary>
/// <param name="MovementAnimation">A mozgásállapot animációja helyett mutatandó animáció; <c>null</c>: a szokásos.</param>
/// <param name="Props">A karaktertől külön rajzolt kellékek (pl. a földön fekvő kagyló, a két pálmafa), ha vannak.</param>
/// <param name="HiddenOverlays">Az aktív overlay-ek közül ezek ne látszódjanak (pl. az „Unatkozás” egy jelenet alatt).</param>
public readonly record struct ActionFrame(
    IAnimation? MovementAnimation,
    IReadOnlyList<PropRenderItem>? Props = null,
    IReadOnlyCollection<IAnimation>? HiddenOverlays = null)
{
    /// <summary>Nincs futó akció: minden a szokásos.</summary>
    public static ActionFrame None => default;

    /// <summary>Az első kellék, ha van (a kellékelejtésnél az egyetlen).</summary>
    public PropRenderItem? Prop => Props is [var first, ..] ? first : null;
}

/// <summary>
/// A karakter akcióinak vezérlője (docs/character_engine/actions.md). Minden szimulációs lépés után megnézi, hogy a
/// karakter a beállított eséllyel belekezd-e egy akcióba (séta indulásakor a kellék elejtése, tétlenség kezdetén a
/// medence), illetve hogy a felhasználó elég ideje inaktív-e egy unatkozós jelenethez (napozás, függőágy), és a futó
/// akció fázisait lépteti.
/// </summary>
/// <remarks>
/// <para>
/// <b>Interceptor:</b> a vezérlő a mozgási állapotgép elé ékelődik: a <see cref="IDirectableMovement.Directive"/>-vel
/// megállítja vagy egy célponthoz küldi a karaktert, és felülírja a mutatott animációt. Maga az állapotgép (és a fizika)
/// nem tud az akciókról, így az esés és a megragadás akció közben is a szokásos módon működik.
/// </para>
/// <para>
/// <b>Szálkezelés:</b> mint az állapotgépet, ezt is csak a <c>RenderManager</c> hívja a saját zárja alatt; az
/// akciók listáját az <see cref="ICharacterActionProvider"/> szálbiztosan, nem változó pillanatképként adja. Kivétel a
/// <see cref="RequestBoredomScene"/>: bármelyik szálról hívható, a kérést a következő lépés veszi át.
/// </para>
/// </remarks>
public sealed class CharacterActionController : ICharacterActionTrigger
{
    /// <summary>Ennyiszer gyorsabban rohan a karakter a kellékért, mint ahogy sétál.</summary>
    public const double RunSpeedMultiplier = 2.2;

    /// <summary>Ennyi idő után évül el egy kért jelenet, ha addig nem indulhatott el (pl. túl keskeny a felület).</summary>
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromSeconds(30);

    private const int NoRequest = -1;

    private readonly ICharacterActionProvider _provider;
    private readonly IPhysicsEngine _physics;
    private readonly Func<double> _random;

    /// <summary>Akciónként: a vezérlő órája szerint mikortól indulhat újra (a szünet vége).</summary>
    private readonly Dictionary<int, TimeSpan> _availableAt = [];

    /// <summary>A vezérlő órája szerint mikortól indulhat újra unatkozós jelenet (bármelyik; a szünet közös).</summary>
    private TimeSpan _boredomAvailableAt;

    private TimeSpan _clock;
    private MovementState? _previousState;
    private RunningAction? _running;

    /// <summary>A más szálról érkezett, még át nem vett kérés fajtája (<see cref="NoRequest"/>: nincs).</summary>
    private int _incomingRequest = NoRequest;

    /// <summary>Az átvett, indulásra váró kérés.</summary>
    private CharacterActionKind? _requested;
    private TimeSpan _requestExpiresAt;

    /// <param name="provider">Az akciók forrása (a Konfigurációs motor).</param>
    /// <param name="physics">A kellék eséséhez és a platformok vizsgálatához; ha <c>null</c>, alapértelmezett motor.</param>
    /// <param name="random">Egyenletes véletlen a [0, 1) tartományban; a tesztek rögzített értéket adhatnak meg.</param>
    public CharacterActionController(ICharacterActionProvider provider, IPhysicsEngine? physics = null, Func<double>? random = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _physics = physics ?? new PhysicsEngine();
        _random = random ?? Random.Shared.NextDouble;
    }

    /// <summary>A futó akció neve, vagy <c>null</c>, ha nincs.</summary>
    public string? ActiveActionName => _running?.Definition.Name;

    /// <inheritdoc />
    public bool RequestJump()
    {
        if (_provider.GetActions().All(a => a.Kind != CharacterActionKind.Jump))
        {
            return false;
        }

        Interlocked.Exchange(ref _incomingRequest, (int)CharacterActionKind.Jump);
        return true;
    }

    /// <inheritdoc />
    public bool RequestBoredomScene(CharacterActionKind kind)
    {
        if (!CharacterActionPhases.IsBoredom(kind) || _provider.GetActions().All(a => a.Kind != kind))
        {
            return false;
        }

        Interlocked.Exchange(ref _incomingRequest, (int)kind);
        return true;
    }

    /// <summary>
    /// Egy lépés a fizikai modell léptetése után: elindít egy akciót, ha a karakter most lépett a kiváltó állapotba és
    /// az esély úgy hozza (vagy a felhasználó elég ideje inaktív egy unatkozós jelenethez), illetve lépteti a futót. Ha
    /// a futó akció eltűnt a konfigurációból (újratöltés), leáll.
    /// </summary>
    /// <param name="inactivityMinutes">A felhasználó inaktivitása percben (az OS motortól); <c>null</c>, ha nincs adat.</param>
    public ActionFrame Step(
        TimeSpan deltaTime,
        ICharacterPhysicsModel body,
        IDirectableMovement control,
        IReadOnlyList<PlatformSegment> platforms,
        int? inactivityMinutes = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(platforms);

        var dt = deltaTime <= TimeSpan.Zero ? TimeSpan.Zero
            : deltaTime > _physics.Settings.MaxDeltaTime ? _physics.Settings.MaxDeltaTime : deltaTime;
        _clock += dt;

        var actions = _provider.GetActions();
        var state = body.State;
        var previous = _previousState;
        _previousState = state;
        var context = new ActionContext(dt, body, control, platforms, _physics, _provider, _random, inactivityMinutes);

        if (TryStartRequested(actions, context))
        {
            return WithBoredomOverlays(_running!.Frame(context), actions, context);
        }

        if (_running is not null)
        {
            if (!actions.Any(a => ReferenceEquals(a, _running.Definition)) || !_running.Step(context))
            {
                Finish(control);
            }
            else
            {
                return WithBoredomOverlays(_running.Frame(context), actions, context);
            }
        }

        if (platforms.Count > 0 && !context.IsAirborne && control.Directive.Kind == MovementDirectiveKind.Free)
        {
            TryStartBoredom(actions, context);
        }

        if (_running is null && previous is { } before && before != state && platforms.Count > 0 &&
            TriggeredKinds(state, control) is { } kinds)
        {
            TryStart(kinds, actions, context);
        }

        return WithBoredomOverlays(_running?.Frame(context) ?? ActionFrame.None, actions, context);
    }

    /// <summary>
    /// Unatkozás alatt (van bekapcsolt unatkozós akció, és a felhasználó legalább annyi perce inaktív) az inaktivitás
    /// szabályainak overlay-e (pl. a tengeri csillag jobb felül) csak séta közben látszik: a jelenet alatt és tétlenül
    /// nem.
    /// </summary>
    private ActionFrame WithBoredomOverlays(ActionFrame frame, IReadOnlyList<CharacterActionDefinition> actions, ActionContext context)
    {
        bool bored = _running is BoredomSceneAction ||
                     actions.Any(a => CharacterActionPhases.IsBoredom(a.Kind) && context.IsInactiveFor(a));
        if (!bored || (context.Body.State == MovementState.Walking && _running is not BoredomSceneAction))
        {
            return frame;
        }

        var hidden = _provider.GetOverlayAnimationsFor(Metric.Inactivity);
        return hidden.Count == 0 ? frame : frame with { HiddenOverlays = hidden };
    }

    /// <summary>
    /// A kért jelenet vagy ugrás indítása (<see cref="RequestBoredomScene"/>, <see cref="RequestJump"/>), ha már lehet: a
    /// futó akciót megszakítja, a szünetet, a súlyt és az esélyt nem nézi. Amíg nem indulhat (pl. a levegőben van, nincs
    /// elérhető cél), a kérés a <see cref="RequestLifetime"/> végéig vár.
    /// </summary>
    private bool TryStartRequested(IReadOnlyList<CharacterActionDefinition> actions, ActionContext context)
    {
        int incoming = Interlocked.Exchange(ref _incomingRequest, NoRequest);
        if (incoming != NoRequest)
        {
            _requested = (CharacterActionKind)incoming;
            _requestExpiresAt = _clock + RequestLifetime;
        }

        if (_requested is not { } kind)
        {
            return false;
        }

        var action = actions.FirstOrDefault(a => a.Kind == kind);
        if (action is null || _clock >= _requestExpiresAt)
        {
            _requested = null;
            return false;
        }

        if (context.IsAirborne || context.Platforms.Count == 0 || context.Control.IsJumping)
        {
            return false;
        }

        if (kind == CharacterActionKind.Jump)
        {
            if (JumpAction.ChooseTarget(action, context) is null)
            {
                return false;
            }

            _requested = null;
            Finish(context.Control);
            _running = JumpAction.TryCreate(action, context);
            return _running is not null;
        }

        if (context.InactivityMinutes is not >= 1 || !BoredomSceneAction.Fits(action, context))
        {
            return false;
        }

        _requested = null;
        Finish(context.Control);
        _running = new BoredomSceneAction(action, context);
        return true;
    }

    /// <summary>
    /// Unatkozós jelenet indítása: a felhasználó elég ideje inaktív, és a közös szünet lejárt. Az alkalmas akciók közül
    /// (a függőágyhoz elég széles felület kell) a súlyuk (<see cref="CharacterActionDefinition.ChancePercent"/>)
    /// arányában választ.
    /// </summary>
    private void TryStartBoredom(IReadOnlyList<CharacterActionDefinition> actions, ActionContext context)
    {
        if (_clock < _boredomAvailableAt)
        {
            return;
        }

        var candidates = actions
            .Where(a => CharacterActionPhases.IsBoredom(a.Kind) && a.ChancePercent > 0 && context.IsInactiveFor(a) &&
                        _clock >= _availableAt.GetValueOrDefault(a.Id) && BoredomSceneAction.Fits(a, context))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        double pick = _random() * candidates.Sum(a => a.ChancePercent);
        var chosen = candidates[^1];
        foreach (var candidate in candidates)
        {
            if (pick < candidate.ChancePercent)
            {
                chosen = candidate;
                break;
            }

            pick -= candidate.ChancePercent;
        }

        _running = new BoredomSceneAction(chosen, context);
    }

    private static readonly CharacterActionKind[] WalkStartKinds = [CharacterActionKind.PropDrop, CharacterActionKind.Jump];
    private static readonly CharacterActionKind[] IdleStartKinds = [CharacterActionKind.Pool];

    /// <summary>
    /// A kiváltó állapotváltás fajtái: séta indulása → kellék elejtése vagy ugrás, tétlenség kezdete → medence. A
    /// csak a karakter saját (nem akció által vezérelt) mozgására vonatkozik.
    /// </summary>
    private static CharacterActionKind[]? TriggeredKinds(MovementState state, IDirectableMovement control) =>
        control.Directive.Kind != MovementDirectiveKind.Free || control.IsJumping ? null : state switch
        {
            MovementState.Walking => WalkStartKinds,
            MovementState.Idle => IdleStartKinds,
            _ => null
        };

    /// <summary>
    /// A kiváltó fajták akciói a konfiguráció sorrendjében: az első, amelyiknek az esély kedvez (és el is indulhat),
    /// indul. Az ugrás akkor sem indul, ha nincs elérhető cél; ilyenkor a következő akció jön.
    /// </summary>
    private void TryStart(CharacterActionKind[] kinds, IReadOnlyList<CharacterActionDefinition> actions, ActionContext context)
    {
        foreach (var action in actions)
        {
            if (!kinds.Contains(action.Kind) || _clock < _availableAt.GetValueOrDefault(action.Id))
            {
                continue;
            }

            if (_random() * 100.0 < action.ChancePercent)
            {
                _running = action.Kind switch
                {
                    CharacterActionKind.PropDrop => new PropDropAction(action, context),
                    CharacterActionKind.Pool => new PoolAction(action, context),
                    CharacterActionKind.Jump => JumpAction.TryCreate(action, context),
                    _ => null
                };
                if (_running is not null)
                {
                    return;
                }
            }
        }
    }

    private void Finish(IDirectableMovement control)
    {
        if (_running is null)
        {
            return;
        }

        control.Directive = MovementDirective.Free;
        _availableAt[_running.Definition.Id] = _clock + _running.Definition.Cooldown;
        if (CharacterActionPhases.IsBoredom(_running.Definition.Kind))
        {
            _boredomAvailableAt = _clock + _running.Definition.Cooldown;
        }

        _running = null;
    }
}

/// <summary>Egy lépés adatai a futó akciónak.</summary>
internal readonly record struct ActionContext(
    TimeSpan DeltaTime,
    ICharacterPhysicsModel Body,
    IDirectableMovement Control,
    IReadOnlyList<PlatformSegment> Platforms,
    IPhysicsEngine Physics,
    ICharacterActionProvider Provider,
    Func<double> Random,
    int? InactivityMinutes = null)
{
    /// <summary>A karakter a levegőben van (esik, vagy fogják).</summary>
    public bool IsAirborne => Body.State is MovementState.Falling or MovementState.Dragging;

    /// <summary>A felhasználó legalább az akció küszöbéig inaktív (ha nincs adat: nem).</summary>
    public bool IsInactiveFor(CharacterActionDefinition definition) =>
        InactivityMinutes is { } minutes && minutes >= Math.Max(1, definition.InactivityMinutes);

    public IAnimation Animation(CharacterActionDefinition definition, CharacterActionPhase phase) => definition.Animations[phase];

    /// <summary>Véletlen időtartam az akció beállított tartományában.</summary>
    public TimeSpan RandomDuration(CharacterActionDefinition definition) =>
        definition.MinDuration + ((definition.MaxDuration - definition.MinDuration) * Random());
}

/// <summary>Egy futó akció (a fajtánként eltérő fázissorrend; Strategy).</summary>
internal abstract class RunningAction(CharacterActionDefinition definition)
{
    public CharacterActionDefinition Definition { get; } = definition;

    /// <summary>Egy lépés; hamis, ha az akció véget ért (vagy megszakadt).</summary>
    public abstract bool Step(ActionContext context);

    /// <summary>A lépés utáni megjelenés.</summary>
    public abstract ActionFrame Frame(ActionContext context);
}

/// <summary>
/// Ugrás: séta helyett kiválaszt egy elérhető másik felületet (ablak teteje vagy a tálca), leguggol (egyszer), átrepül
/// (ismétlődik, amíg a levegőben van), és landol (egyszer). Ha megfogják, a jelenet megszakad. A repülést az állapotgép
/// végzi (<see cref="MovementDirectiveKind.JumpTo"/>), a guggolás ideje az elrugaszkodás késleltetése.
/// </summary>
/// <remarks>
/// Elérhető cél (a karakter <c>w</c> szélességéhez és <c>h</c> magasságához mérve):
/// <list type="bullet">
///   <item>nem az a felület, amelyen áll, és legalább <see cref="MinTargetWidthRatio"/> · <c>w</c> széles;</item>
///   <item>legfeljebb <see cref="MaxRiseRatio"/> · <c>h</c>-val van feljebb (lefelé bármennyit ugrik, pl. a tálcára);</item>
///   <item>a landolási pont legfeljebb <see cref="MaxSideRatio"/> · <c>w</c>-re van oldalra;</item>
///   <item>ha alatta van a kiinduló felületnek, a landolási pont annak szélén kívül esik (különben a kiinduló ablak útban
///   lenne).</item>
/// </list>
/// A landolási pont a célon a karakterhez legközelebbi hely, a széltől fél szélességnyire; a lejjebb lévő, átfedő célnál
/// a kiinduló felület valamelyik széle mögött. Több cél közül véletlenszerűen választ.
/// </remarks>
internal sealed class JumpAction : RunningAction
{
    public const double MaxRiseRatio = 2.5;
    public const double MaxSideRatio = 4.0;
    public const double MinTargetWidthRatio = 0.8;

    private enum Stage { Crouching, Flying, Landing }

    private Stage _stage = Stage.Crouching;
    private OneShot _oneShot;

    private JumpAction(CharacterActionDefinition definition, ActionContext context, (double X, double Y) target)
        : base(definition)
    {
        var crouch = context.Animation(definition, CharacterActionPhase.Start);
        _oneShot = new OneShot(crouch, context.Provider);
        context.Control.Directive = MovementDirective.JumpTo(target.X, target.Y, OneShot.Length(crouch));
        Target = target;
    }

    /// <summary>A választott landolási pont.</summary>
    public (double X, double Y) Target { get; }

    /// <summary>Elindítja az ugrást, ha van elérhető cél; különben <c>null</c>.</summary>
    public static JumpAction? TryCreate(CharacterActionDefinition definition, ActionContext context) =>
        ChooseTarget(definition, context) is { } target ? new JumpAction(definition, context, target) : null;

    /// <summary>Az elérhető célok közül egy véletlenszerű landolási pont; <c>null</c>, ha nincs.</summary>
    internal static (double X, double Y)? ChooseTarget(CharacterActionDefinition definition, ActionContext context)
    {
        if (context.Physics.FindSupportingPlatform(context.Body.X, context.Body.Y, context.Platforms) is not { } origin)
        {
            return null;
        }

        var loop = context.Animation(definition, CharacterActionPhase.Loop);
        double w = loop.GetWidth() > 0 ? loop.GetWidth() : 100;
        double h = loop.GetHeight() > 0 ? loop.GetHeight() : 100;
        double x = context.Body.X;

        var targets = new List<(double X, double Y)>();
        foreach (var platform in context.Platforms)
        {
            if (platform == origin || platform.RightX - platform.LeftX < MinTargetWidthRatio * w)
            {
                continue;
            }

            double rise = origin.Y - platform.Y;
            if (rise > MaxRiseRatio * h)
            {
                continue;
            }

            if (LandingX(platform, origin, x, w, below: rise < 0) is { } landingX && Math.Abs(landingX - x) <= MaxSideRatio * w)
            {
                targets.Add((landingX, platform.Y));
            }
        }

        return targets.Count == 0 ? null : targets[Math.Min(targets.Count - 1, (int)(context.Random() * targets.Count))];
    }

    private static double? LandingX(PlatformSegment target, PlatformSegment origin, double x, double w, bool below)
    {
        double left = target.LeftX + Math.Min(w / 2, (target.RightX - target.LeftX) / 2);
        double right = target.RightX - Math.Min(w / 2, (target.RightX - target.LeftX) / 2);
        double nearest = Math.Clamp(x, left, right);
        if (!below || nearest < origin.LeftX - (w / 2) || nearest > origin.RightX + (w / 2))
        {
            return nearest;
        }

        // A kiinduló felület alatt: valamelyik széle mögé ugrik, a közelebbi felé.
        double beforeLeft = Math.Min(origin.LeftX - (w / 2), right);
        double afterRight = Math.Max(origin.RightX + (w / 2), left);
        var options = new List<double>();
        if (beforeLeft >= left && beforeLeft < origin.LeftX - (w / 2) + 1e-9)
        {
            options.Add(beforeLeft);
        }

        if (afterRight <= right && afterRight > origin.RightX + (w / 2) - 1e-9)
        {
            options.Add(afterRight);
        }

        return options.Count == 0 ? null : options.MinBy(o => Math.Abs(o - x));
    }

    public override bool Step(ActionContext context)
    {
        if (context.Body.State == MovementState.Dragging)
        {
            return false;
        }

        switch (_stage)
        {
            case Stage.Crouching:
                _oneShot.Advance(context.DeltaTime);
                if (context.Control.IsJumping)
                {
                    _stage = Stage.Flying;
                    context.Provider.RestartAnimation(context.Animation(Definition, CharacterActionPhase.Loop));
                }
                else if (context.IsAirborne)
                {
                    return false; // elrugaszkodás előtt eltűnt alóla az ablak
                }

                break;

            case Stage.Flying when !context.Control.IsJumping && !context.IsAirborne:
                _stage = Stage.Landing;
                context.Control.Directive = MovementDirective.Hold;
                _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.End), context.Provider);
                break;

            case Stage.Landing when context.IsAirborne:
                return false;

            case Stage.Landing when _oneShot.Advance(context.DeltaTime):
                return false;
        }

        return true;
    }

    public override ActionFrame Frame(ActionContext context) => new(context.Animation(Definition, _stage switch
    {
        Stage.Crouching => CharacterActionPhase.Start,
        Stage.Flying => CharacterActionPhase.Loop,
        _ => CharacterActionPhase.End
    }));
}

/// <summary>
/// Egy egyszer lejátszódó fázis órája: a fázis elején az animációt az első képkockától indítja, és a fázis akkor ér
/// véget, amikor az utolsó képkocka is látszott (fél képkockával előbb, hogy a loopoló animáció ne ugorjon vissza).
/// </summary>
internal sealed class OneShot
{
    private static readonly TimeSpan MinimumLength = TimeSpan.FromMilliseconds(100);
    private TimeSpan _remaining;

    public OneShot(IAnimation animation, ICharacterActionProvider provider)
    {
        provider.RestartAnimation(animation);
        _remaining = Length(animation);
    }

    /// <summary>Egy egyszer lejátszódó fázis hossza: az utolsó képkocka közepéig (legalább 100 ms).</summary>
    public static TimeSpan Length(IAnimation animation)
    {
        double fps = animation.FramesPerSecond > 0 ? animation.FramesPerSecond : 10.0;
        var length = TimeSpan.FromSeconds((Math.Max(1, animation.FrameCount) - 0.5) / fps);
        return length < MinimumLength ? MinimumLength : length;
    }

    /// <summary>Lépteti az órát; igaz, ha a fázis véget ért.</summary>
    public bool Advance(TimeSpan deltaTime)
    {
        _remaining -= deltaTime;
        return _remaining <= TimeSpan.Zero;
    }
}

/// <summary>
/// Medence: tétlenül előveszi (egyszer), egy ideig benne úszik (ismétlődik), majd elpakolja (egyszer). Közben helyben
/// áll; ha leesik vagy megfogják, a jelenet megszakad.
/// </summary>
internal sealed class PoolAction : RunningAction
{
    private enum Stage { Start, Loop, End }

    private Stage _stage = Stage.Start;
    private OneShot _oneShot;
    private TimeSpan _loopRemaining;

    public PoolAction(CharacterActionDefinition definition, ActionContext context)
        : base(definition)
    {
        context.Control.Directive = MovementDirective.Hold;
        _oneShot = new OneShot(context.Animation(definition, CharacterActionPhase.Start), context.Provider);
    }

    public override bool Step(ActionContext context)
    {
        if (context.IsAirborne)
        {
            return false;
        }

        switch (_stage)
        {
            case Stage.Start when _oneShot.Advance(context.DeltaTime):
                _stage = Stage.Loop;
                _loopRemaining = context.RandomDuration(Definition);
                context.Provider.RestartAnimation(context.Animation(Definition, CharacterActionPhase.Loop));
                break;

            case Stage.Loop:
                _loopRemaining -= context.DeltaTime;
                if (_loopRemaining <= TimeSpan.Zero)
                {
                    _stage = Stage.End;
                    _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.End), context.Provider);
                }

                break;

            case Stage.End when _oneShot.Advance(context.DeltaTime):
                return false;
        }

        return true;
    }

    public override ActionFrame Frame(ActionContext context) => new(
        context.Animation(Definition, _stage switch
        {
            Stage.Start => CharacterActionPhase.Start,
            Stage.Loop => CharacterActionPhase.Loop,
            _ => CharacterActionPhase.End
        }));
}

/// <summary>
/// Unatkozós jelenet (<see cref="CharacterActionKind.Sunbathe"/>, <see cref="CharacterActionKind.Hammock"/>): eleje
/// (egyszer), közepe a beállított ideig (alapból 2–3 perc, ismétlődik), vége (egyszer). Ha a felhasználó közben
/// visszatér (az inaktivitás a küszöb alá esik), rögtön a vége jön; ha leesik vagy megfogják, a jelenet megszakad.
/// </summary>
/// <remarks>
/// A függőágy két pálmafája két külön kellék (<see cref="CharacterActionPhase.LeftProp"/>,
/// <see cref="CharacterActionPhase.RightProp"/>) a karakter két oldalán; a karakter mérete nem változik. A fák a
/// karakter szélességének <see cref="PropOffsetRatio"/>-szorosára állnak a talppontjától, így a törzsük a karakter
/// képének két szélére esik, ahová a kötelek vannak kötve. Ehhez a felületen elég hely kell: kezdés előtt a karakter
/// odasétál, ahol a fák elférnek, és ha sehol sem férnek el, ez a jelenet nem választható.
/// </remarks>
internal sealed class BoredomSceneAction : RunningAction
{
    /// <summary>A pálmafák távolsága a talpponttól, a karakter szélességének arányában.</summary>
    public const double PropOffsetRatio = 0.47;

    /// <summary>A pálmafák lombja ennyivel lóg túl a törzsön kifelé (a szélesség arányában); ennyi hely kell még.</summary>
    private const double CrownOverhangRatio = 0.12;

    private enum Stage { Positioning, Start, Loop, End }

    /// <summary>Ez alá eső inaktivitásnál a felhasználó visszatért (kért jelenetnél a küszöbnél kisebb is lehet).</summary>
    private readonly int _endBelowMinutes;

    private Stage _stage;
    private OneShot? _oneShot;
    private TimeSpan _loopRemaining;
    private double _anchorX;
    private double _anchorY;

    public BoredomSceneAction(CharacterActionDefinition definition, ActionContext context)
        : base(definition)
    {
        _endBelowMinutes = Math.Max(1, Math.Min(definition.InactivityMinutes, context.InactivityMinutes ?? 0));
        if (HasSideProps(definition) && TargetX(definition, context) is { } target && Math.Abs(target - context.Body.X) > 0.5)
        {
            _stage = Stage.Positioning;
            context.Control.Directive = MovementDirective.GoTo(target, 1.0);
        }
        else
        {
            BeginStart(context);
        }
    }

    /// <summary>Elfér-e a jelenet azon a felületen, ahol a karakter áll (a függőágy fáinak elég széles felület kell).</summary>
    public static bool Fits(CharacterActionDefinition definition, ActionContext context) =>
        !HasSideProps(definition) || TargetX(definition, context) is not null;

    private static bool HasSideProps(CharacterActionDefinition definition) =>
        definition.Animations.ContainsKey(CharacterActionPhase.LeftProp) &&
        definition.Animations.ContainsKey(CharacterActionPhase.RightProp);

    private static double Width(CharacterActionDefinition definition)
    {
        int width = definition.Animations[CharacterActionPhase.Loop].GetWidth();
        return width > 0 ? width : 100;
    }

    /// <summary>A legközelebbi hely a felületen, ahol a két fa elfér; <c>null</c>, ha sehol.</summary>
    private static double? TargetX(CharacterActionDefinition definition, ActionContext context)
    {
        if (context.Physics.FindSupportingPlatform(context.Body.X, context.Body.Y, context.Platforms) is not { } ground)
        {
            return null;
        }

        double reach = Width(definition) * (PropOffsetRatio + CrownOverhangRatio);
        double left = ground.LeftX + reach;
        double right = ground.RightX - reach;
        return left > right ? null : Math.Clamp(context.Body.X, left, right);
    }

    private void BeginStart(ActionContext context)
    {
        context.Control.Directive = MovementDirective.Hold;
        (_anchorX, _anchorY) = (context.Body.X, context.Body.Y);
        _stage = Stage.Start;
        _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.Start), context.Provider);
    }

    private void BeginEnd(ActionContext context)
    {
        _stage = Stage.End;
        _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.End), context.Provider);
    }

    public override bool Step(ActionContext context)
    {
        if (context.IsAirborne)
        {
            return false;
        }

        bool userIsBack = (context.InactivityMinutes ?? 0) < _endBelowMinutes;
        switch (_stage)
        {
            case Stage.Positioning when userIsBack:
                return false;

            case Stage.Positioning:
                if (context.Control.IsAtTarget)
                {
                    BeginStart(context);
                }

                break;

            case Stage.Start or Stage.Loop when userIsBack:
                BeginEnd(context);
                break;

            case Stage.Start when _oneShot!.Advance(context.DeltaTime):
                _stage = Stage.Loop;
                _loopRemaining = context.RandomDuration(Definition);
                context.Provider.RestartAnimation(context.Animation(Definition, CharacterActionPhase.Loop));
                break;

            case Stage.Loop:
                _loopRemaining -= context.DeltaTime;
                if (_loopRemaining <= TimeSpan.Zero)
                {
                    BeginEnd(context);
                }

                break;

            case Stage.End when _oneShot!.Advance(context.DeltaTime):
                return false;
        }

        return true;
    }

    public override ActionFrame Frame(ActionContext context)
    {
        if (_stage == Stage.Positioning)
        {
            return ActionFrame.None;
        }

        var animation = context.Animation(Definition, _stage switch
        {
            Stage.Start => CharacterActionPhase.Start,
            Stage.Loop => CharacterActionPhase.Loop,
            _ => CharacterActionPhase.End
        });
        if (!HasSideProps(Definition))
        {
            return new ActionFrame(animation);
        }

        double offset = Width(Definition) * PropOffsetRatio;
        return new ActionFrame(animation,
        [
            new PropRenderItem(_anchorX - offset, _anchorY, context.Animation(Definition, CharacterActionPhase.LeftProp)),
            new PropRenderItem(_anchorX + offset, _anchorY, context.Animation(Definition, CharacterActionPhase.RightProp)),
        ]);
    }
}

/// <summary>
/// Kellék elejtése: séta indulásakor elejti a kelléket (egyszer), egy véletlen ideig nélküle él (a szokásos mozgással,
/// de kellék nélküli animációkkal), majd megrémül (egyszer), és a kellékért indul. Ha ugyanazon a felületen van, odarohan
/// és felveszi (egyszer), utána tétlenként folytatja. Ha más felületen van, a hozzá legközelebbi pontra sétál, és ott
/// szomorúan vár, amíg a két felület egy nem lesz (pl. a felhasználó odaviszi, vagy a kellék leesik hozzá).
/// </summary>
internal sealed class PropDropAction : RunningAction
{
    private enum Stage { Dropping, Carefree, Startled, Seeking, PickingUp }

    private readonly double _startX;
    private readonly double _startY;
    private Stage _stage = Stage.Dropping;
    private OneShot _oneShot;
    private TimeSpan _carefreeRemaining;
    private PropBody? _prop;
    private bool _samePlatform;

    public PropDropAction(CharacterActionDefinition definition, ActionContext context)
        : base(definition)
    {
        context.Control.Directive = MovementDirective.Hold;
        (_startX, _startY) = (context.Body.X, context.Body.Y);
        _oneShot = new OneShot(context.Animation(definition, CharacterActionPhase.Drop), context.Provider);
    }

    public override bool Step(ActionContext context)
    {
        _prop?.Step(context.DeltaTime, context.Platforms);

        switch (_stage)
        {
            case Stage.Dropping:
                if (context.IsAirborne)
                {
                    // Elejtés közben felkapták vagy leesett: a kellék ott marad, ahol elejtette.
                    EnterCarefree(context, _startX, _startY);
                }
                else if (_oneShot.Advance(context.DeltaTime))
                {
                    EnterCarefree(context, context.Body.X, context.Body.Y);
                }

                break;

            case Stage.Carefree:
                _carefreeRemaining -= context.DeltaTime;
                if (_carefreeRemaining <= TimeSpan.Zero && !context.IsAirborne)
                {
                    _stage = Stage.Startled;
                    context.Control.Directive = MovementDirective.Hold;
                    _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.Startle), context.Provider);
                }

                break;

            case Stage.Startled:
                if (context.IsAirborne || _oneShot.Advance(context.DeltaTime))
                {
                    _stage = Stage.Seeking;
                }

                break;

            case Stage.Seeking:
                Seek(context);
                break;

            case Stage.PickingUp:
                // Ha felvétel közben felkapják, a kellék már nála van: az akció véget ér.
                if (context.IsAirborne || _oneShot.Advance(context.DeltaTime))
                {
                    return false;
                }

                break;
        }

        return true;
    }

    private void EnterCarefree(ActionContext context, double x, double y)
    {
        _prop = new PropBody(context.Physics, x, y);
        _stage = Stage.Carefree;
        _carefreeRemaining = context.RandomDuration(Definition);
        context.Control.Directive = MovementDirective.Free;
    }

    private void Seek(ActionContext context)
    {
        if (context.IsAirborne || _prop is null)
        {
            return;
        }

        var bodySupport = context.Physics.FindSupportingPlatform(context.Body.X, context.Body.Y, context.Platforms);
        var propSupport = _prop.Support(context.Platforms);
        _samePlatform = bodySupport is { } a && propSupport is { } b && a == b;

        // Ugyanazon a felületen rohan érte; különben a legközelebbi pontra sétál (az állapotgép a célt a felületre
        // igazítja), és ott vár.
        double speed = _samePlatform ? CharacterActionController.RunSpeedMultiplier : 1.0;
        var directive = context.Control.Directive;
        if (directive.Kind != MovementDirectiveKind.GoTo ||
            Math.Abs(directive.TargetX - _prop.X) > 0.5 ||
            directive.SpeedMultiplier != speed)
        {
            context.Control.Directive = MovementDirective.GoTo(_prop.X, speed);
            return;
        }

        if (_samePlatform && context.Control.IsAtTarget)
        {
            _stage = Stage.PickingUp;
            _prop = null;
            context.Control.Directive = MovementDirective.Hold;
            _oneShot = new OneShot(context.Animation(Definition, CharacterActionPhase.PickUp), context.Provider);
        }
    }

    public override ActionFrame Frame(ActionContext context)
    {
        var state = context.Body.State;
        var empty = CharacterActionPhases.EmptyHanded(state);
        var phase = _stage switch
        {
            Stage.Dropping => context.IsAirborne ? empty : CharacterActionPhase.Drop,
            Stage.Carefree => empty,
            Stage.Startled => context.IsAirborne ? empty : CharacterActionPhase.Startle,
            Stage.Seeking when context.IsAirborne => empty,
            Stage.Seeking when state == MovementState.Walking => _samePlatform ? CharacterActionPhase.Run : CharacterActionPhase.EmptyWalking,
            // Szomorú csak a legközelebbi ponton, ahol már nem tud közelebb menni; addig kellék nélkül áll.
            Stage.Seeking => !_samePlatform && context.Control.IsAtTarget ? CharacterActionPhase.Sad : CharacterActionPhase.EmptyIdle,
            _ => CharacterActionPhase.PickUp
        };

        IReadOnlyList<PropRenderItem>? props = _prop is null ? null
            : [new PropRenderItem(_prop.X, _prop.Y, context.Animation(Definition, CharacterActionPhase.Prop))];
        return new ActionFrame(context.Animation(Definition, phase), props);
    }
}
