namespace ConfigurationEngine.Model;

using MonkeyStack.Core.Character;

/// <summary>
/// A karakter egy akciója: véletlenszerűen induló, több fázisból álló jelenet (pl. elejti a kagylót, medencézik).
/// A fázisok sorrendjét a <see cref="Kind"/> határozza meg, az animációikat az <see cref="Animations"/>.
/// Érvényes értékek: docs/configuration_engine/actions_schema.md.
/// </summary>
public class CharacterAction
{
    /// <summary>Elsődleges kulcs; új, még nem mentett akciónál 0 vagy egy egyedi negatív ideiglenes azonosító.</summary>
    public int Id { get; set; }

    /// <summary>Megjelenített név.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kikapcsolt akció tárolódik, de nem indul el.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Az akció fajtája; ez határozza meg a fázisokat (<see cref="CharacterActionPhases.For"/>).</summary>
    public CharacterActionKind Kind { get; set; }

    /// <summary>Az indulás esélye (%) minden alkalommal, amikor a karakter a kiváltó állapotba lép.</summary>
    public int ChancePercent { get; set; }

    /// <summary>Az akció vége után ennyi másodpercig nem indulhat újra.</summary>
    public int CooldownSeconds { get; set; }

    /// <summary>A változó hosszú fázis (kellék nélküli időszak, úszás) legrövidebb hossza másodpercben.</summary>
    public int MinDurationSeconds { get; set; }

    /// <summary>A változó hosszú fázis leghosszabb hossza másodpercben.</summary>
    public int MaxDurationSeconds { get; set; }

    /// <summary>
    /// Unatkozós fajtánál (<see cref="CharacterActionPhases.IsBoredom"/>): ennyi perc felhasználói inaktivitás után indul.
    /// Más fajtánál nincs szerepe (0).
    /// </summary>
    public int InactivityMinutes { get; set; }

    /// <summary>Az akció összes animációjának lejátszási sebessége, képkocka / másodperc.</summary>
    public double FramesPerSecond { get; set; } = 10.0;

    /// <summary>Fázisonként egy animációs forrás (a fajta minden kötelező fázisához).</summary>
    public List<CharacterActionAnimation> Animations { get; set; } = [];
}

/// <summary>Egy akció egy fázisához rendelt animációs forrás.</summary>
public class CharacterActionAnimation
{
    /// <summary>Az akció azonosítója (a kulcs része).</summary>
    public int CharacterActionId { get; set; }

    /// <summary>A fázis (a kulcs része).</summary>
    public CharacterActionPhase Phase { get; set; }

    /// <summary>A fázis <see cref="AnimationSource"/>-ának azonosítója.</summary>
    public int AnimationSourceId { get; set; }
}
