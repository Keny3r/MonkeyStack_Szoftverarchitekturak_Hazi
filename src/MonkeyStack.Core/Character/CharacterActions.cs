namespace MonkeyStack.Core.Character;

using MonkeyStack.Core.Animation;

/// <summary>
/// A karakter akcióinak fajtái. Az akció egy véletlenszerűen induló, több fázisból álló jelenet, amely egy időre átveszi
/// a karakter mozgását (docs/character_engine/actions.md). A fázisok sorrendjét a fajta határozza meg, a paramétereit és
/// az animációit a konfiguráció.
/// </summary>
public enum CharacterActionKind
{
    /// <summary>
    /// Séta közben elejti a kellékét (pl. a kagylót), egy ideig nélküle sétál, majd megrémül, odarohan, és felveszi.
    /// Ha nem éri el (más platformon van), a legközelebbi ponton szomorúan vár.
    /// </summary>
    PropDrop,

    /// <summary>Tétlenül előveszi a medencét, egy ideig benne úszik, majd elpakolja.</summary>
    Pool,

    /// <summary>
    /// Unatkozás: a felhasználó inaktív, ezért előveszi a medencét, és napszemüvegben, hanyatt fekve napozik benne, a
    /// kagylóval az ölében. Felhasználói aktivitásra véget ér.
    /// </summary>
    Sunbathe,

    /// <summary>
    /// Unatkozás: két pálmafa közé (két külön kellék) kifeszít egy függőágyat, és hintázik benne. Felhasználói
    /// aktivitásra véget ér.
    /// </summary>
    Hammock,

    /// <summary>
    /// Séta helyett átugrik egy másik elérhető ablak tetejére, vagy le a tálcára (leguggol, repül, landol). Ha nincs
    /// elérhető cél, a szokásos módon sétál.
    /// </summary>
    Jump
}

/// <summary>Egy akció fázisa: ehhez rendel a konfiguráció egy-egy animációt.</summary>
public enum CharacterActionPhase
{
    /// <summary>Elejti a kelléket (egyszer játszódik le).</summary>
    Drop,

    /// <summary>Észreveszi, hogy nincs meg, és megrémül (egyszer).</summary>
    Startle,

    /// <summary>Rohan a kellékért.</summary>
    Run,

    /// <summary>A kellék nem érhető el (más platformon van): szomorúan vár a legközelebbi ponton.</summary>
    Sad,

    /// <summary>Felveszi a kelléket, a feje fölé emeli (egyszer).</summary>
    PickUp,

    /// <summary>A földön fekvő kellék (a karaktertől külön, a saját helyén rajzolódik).</summary>
    Prop,

    /// <summary>Tétlenkedés kellék nélkül.</summary>
    EmptyIdle,

    /// <summary>Séta kellék nélkül.</summary>
    EmptyWalking,

    /// <summary>Esés kellék nélkül.</summary>
    EmptyFalling,

    /// <summary>Megragadva kellék nélkül.</summary>
    EmptyDragging,

    /// <summary>A jelenet eleje, pl. a medence előkerül (egyszer).</summary>
    Start,

    /// <summary>A jelenet közepe, pl. úszik (ismétlődik a beállított ideig).</summary>
    Loop,

    /// <summary>A jelenet vége, pl. elpakolja a medencét (egyszer).</summary>
    End,

    /// <summary>A karakter bal oldalán álló kellék a jelenet alatt (pl. a bal pálmafa).</summary>
    LeftProp,

    /// <summary>A karakter jobb oldalán álló kellék a jelenet alatt (pl. a jobb pálmafa).</summary>
    RightProp
}

/// <summary>A fajták kötelező fázisai: egy akcióhoz pontosan ezekhez kell animáció.</summary>
public static class CharacterActionPhases
{
    private static readonly CharacterActionPhase[] PropDropPhases =
    [
        CharacterActionPhase.Drop,
        CharacterActionPhase.Startle,
        CharacterActionPhase.Run,
        CharacterActionPhase.Sad,
        CharacterActionPhase.PickUp,
        CharacterActionPhase.Prop,
        CharacterActionPhase.EmptyIdle,
        CharacterActionPhase.EmptyWalking,
        CharacterActionPhase.EmptyFalling,
        CharacterActionPhase.EmptyDragging,
    ];

    private static readonly CharacterActionPhase[] PoolPhases =
    [
        CharacterActionPhase.Start,
        CharacterActionPhase.Loop,
        CharacterActionPhase.End,
    ];

    private static readonly CharacterActionPhase[] HammockPhases =
    [
        CharacterActionPhase.Start,
        CharacterActionPhase.Loop,
        CharacterActionPhase.End,
        CharacterActionPhase.LeftProp,
        CharacterActionPhase.RightProp,
    ];

    /// <summary>A fajta kötelező fázisai, a lejátszás sorrendjében.</summary>
    public static IReadOnlyList<CharacterActionPhase> For(CharacterActionKind kind) => kind switch
    {
        CharacterActionKind.PropDrop => PropDropPhases,
        CharacterActionKind.Pool or CharacterActionKind.Sunbathe or CharacterActionKind.Jump => PoolPhases,
        CharacterActionKind.Hammock => HammockPhases,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    /// <summary>
    /// Unatkozós fajta: nem véletlenül indul egy állapotváltáskor, hanem amikor a felhasználó legalább
    /// <see cref="CharacterActionDefinition.InactivityMinutes"/> perce inaktív, és felhasználói aktivitásra véget ér.
    /// </summary>
    public static bool IsBoredom(CharacterActionKind kind) => kind is CharacterActionKind.Sunbathe or CharacterActionKind.Hammock;

    /// <summary>A kellék nélküli animáció fázisa a mozgásállapothoz.</summary>
    public static CharacterActionPhase EmptyHanded(MovementState state) => state switch
    {
        MovementState.Idle => CharacterActionPhase.EmptyIdle,
        MovementState.Walking => CharacterActionPhase.EmptyWalking,
        MovementState.Falling => CharacterActionPhase.EmptyFalling,
        MovementState.Dragging => CharacterActionPhase.EmptyDragging,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null)
    };
}

/// <summary>
/// Egy bekapcsolt, betölthető akció a futó konfigurációból: a paraméterei és fázisonként egy kész animáció.
/// Létrehozás után nem változik; a Karakter a <c>ICharacterActionProvider</c>-től kapja.
/// </summary>
/// <param name="Id">Az akció azonosítója a konfigurációban.</param>
/// <param name="Name">Megjelenített név.</param>
/// <param name="Kind">Az akció fajtája (a fázisok sorrendje).</param>
/// <param name="ChancePercent">
/// Az indulás esélye minden alkalommal, amikor a karakter a fajta kiváltó állapotába lép
/// (<see cref="CharacterActionKind.PropDrop"/> és <see cref="CharacterActionKind.Jump"/>: séta indulása,
/// <see cref="CharacterActionKind.Pool"/>: tétlenség kezdete).
/// Unatkozós fajtánál (<see cref="CharacterActionPhases.IsBoredom"/>) a súlya: az unatkozós akciók közül ennek arányában
/// választ.
/// </param>
/// <param name="Cooldown">Az akció vége után ennyi ideig nem indulhat újra.</param>
/// <param name="MinDuration">
/// A változó hosszú fázis legrövidebb hossza: <see cref="CharacterActionKind.PropDrop"/>-nál a kellék nélküli
/// gondtalan időszak, <see cref="CharacterActionKind.Pool"/>-nál az úszás.
/// </param>
/// <param name="MaxDuration">A változó hosszú fázis leghosszabb hossza.</param>
/// <param name="Animations">Fázisonként egy animáció (mind a kötelező fázisokhoz, lásd <see cref="CharacterActionPhases.For"/>).</param>
/// <param name="InactivityMinutes">
/// Unatkozós fajtánál: ennyi perc felhasználói inaktivitás után indul, és ha az inaktivitás ez alá esik (a felhasználó
/// visszatért), véget ér. Más fajtánál nincs szerepe.
/// </param>
public sealed record CharacterActionDefinition(
    int Id,
    string Name,
    CharacterActionKind Kind,
    double ChancePercent,
    TimeSpan Cooldown,
    TimeSpan MinDuration,
    TimeSpan MaxDuration,
    IReadOnlyDictionary<CharacterActionPhase, IAnimation> Animations,
    int InactivityMinutes = 0);
