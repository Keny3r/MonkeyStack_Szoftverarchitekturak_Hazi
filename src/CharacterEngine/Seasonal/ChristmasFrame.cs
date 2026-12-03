namespace CharacterEngine.Seasonal;

using System.Windows.Media.Imaging;

/// <summary>
/// A karácsonyi mód egy lépésének megjelenése (docs/character_engine/christmas.md): megváltoztathatatlan, a
/// <see cref="Rendering.CharacterRenderSnapshot"/> része, így a szimulációs szál és a UI szál között szálbiztosan átadható.
/// Minden koordináta képernyő-koordináta (DIP).
/// </summary>
/// <param name="Hat">A mikulássapka, vagy <c>null</c>, ha most nincs (nem karácsony van, vagy a póz nem engedi).</param>
/// <param name="Snowflakes">A hópelyhek.</param>
/// <param name="Snowball">A hógolyó a mancsban vagy repülés közben, ha van.</param>
/// <param name="Splat">A képernyőre csapódott hó, ha van.</param>
/// <param name="GroundSnow">A karakter felületére hullott hó, ha van.</param>
public sealed record ChristmasFrame(
    HatPlacement? Hat,
    IReadOnlyList<Snowflake> Snowflakes,
    SnowballState? Snowball = null,
    SplatState? Splat = null,
    GroundSnow? GroundSnow = null)
{
    /// <summary>Nincs semmi karácsonyi a képernyőn.</summary>
    public static ChristmasFrame Empty { get; } = new(null, []);
}

/// <summary>A sapka: a kép, a forgáspontja (a prém közepe) a képernyőn, a mérete, a dőlése és a tükrözése.</summary>
/// <param name="Image">A sapka képe.</param>
/// <param name="X">A forgáspont X koordinátája a képernyőn (a fejtetőn).</param>
/// <param name="Y">A forgáspont Y koordinátája a képernyőn.</param>
/// <param name="Size">A kép oldalhossza a képernyőn.</param>
/// <param name="PivotX">A forgáspont a képen belül (0–1, tükrözés előtt).</param>
/// <param name="PivotY">A forgáspont a képen belül (0–1).</param>
/// <param name="Angle">Dőlés fokban, az óramutató járásával egyező irányban pozitív.</param>
/// <param name="Flip">Vízszintesen tükrözve (balra néző karakter).</param>
public sealed record HatPlacement(
    BitmapSource Image, double X, double Y, double Size, double PivotX, double PivotY, double Angle, bool Flip);

/// <summary>Egy hópehely: a középpontja, a sugara és az átlátszatlansága (0–1).</summary>
public readonly record struct Snowflake(double X, double Y, double Radius, double Opacity);

/// <summary>A hógolyó: a középpontja és a sugara.</summary>
public sealed record SnowballState(double X, double Y, double Radius);

/// <summary>
/// A képernyőre csapódott hó.
/// </summary>
/// <param name="CenterX">A becsapódás középpontja.</param>
/// <param name="CenterY">A becsapódás középpontja.</param>
/// <param name="Radius">A hófolt sugara.</param>
/// <param name="Seed">A folt alakjának véletlenmagja (minden dobásnál más alak).</param>
/// <param name="Appear">A szétterülés (0–1).</param>
/// <param name="Drip">A lefolyás (0–1): 0 amíg a folt áll, 1 amikor eltűnt.</param>
public sealed record SplatState(double CenterX, double CenterY, double Radius, int Seed, double Appear, double Drip);

/// <summary>A felületre hullott hóréteg: a felület egy szakasza, a felület magassága és a réteg vastagsága.</summary>
public sealed record GroundSnow(double Left, double Right, double Y, double Height);
