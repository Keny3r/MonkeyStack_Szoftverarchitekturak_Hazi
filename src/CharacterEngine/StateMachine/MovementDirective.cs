namespace CharacterEngine.StateMachine;

/// <summary>Az állapotgépnek adott utasítás fajtája (lásd <see cref="MovementDirective"/>).</summary>
public enum MovementDirectiveKind
{
    /// <summary>A beépített viselkedés: tétlenkedés, majd véletlen irányú séta, majd újra tétlenkedés.</summary>
    Free,

    /// <summary>Helyben áll (Idle), az időzítők nem indítják el sétálni.</summary>
    Hold,

    /// <summary>A platformon a cél X felé sétál, és ott megáll (Idle).</summary>
    GoTo,

    /// <summary>
    /// A cél felé fordul, a késleltetés idejéig helyben áll (guggol), majd ívben a cél talppontra ugrik (Falling, amíg
    /// le nem ér). Elrugaszkodáskor az utasítás <see cref="Hold"/>-ra vált, így landolás után nem ugrik újra.
    /// </summary>
    JumpTo
}

/// <summary>
/// Utasítás a mozgási állapotgépnek a talajon töltött állapotokra (Idle, Walking). Az akciók
/// (<see cref="Actions.CharacterActionController"/>) ezzel veszik át egy időre a karakter mozgását: megállítják,
/// vagy egy célpont (pl. az elejtett kagyló) felé küldik. Az esést és a megragadást nem befolyásolja: azok a fizika és
/// a felhasználó döntései, így a karakter akció közben is leesik, és megfogható.
/// </summary>
/// <param name="Kind">Az utasítás fajtája.</param>
/// <param name="TargetX">A cél talppont X koordinátája (csak <see cref="MovementDirectiveKind.GoTo"/>).</param>
/// <param name="SpeedMultiplier">A sétasebesség szorzója (csak <see cref="MovementDirectiveKind.GoTo"/>; pl. futás).</param>
/// <param name="TargetY">A cél talppont Y koordinátája, azaz a célplatform magassága (csak <see cref="MovementDirectiveKind.JumpTo"/>).</param>
/// <param name="Delay">Ennyi ideig áll helyben az elrugaszkodás előtt (csak <see cref="MovementDirectiveKind.JumpTo"/>).</param>
public readonly record struct MovementDirective(
    MovementDirectiveKind Kind,
    double TargetX = 0,
    double SpeedMultiplier = 1.0,
    double TargetY = 0,
    TimeSpan Delay = default)
{
    public static MovementDirective Free => new(MovementDirectiveKind.Free);

    public static MovementDirective Hold => new(MovementDirectiveKind.Hold);

    public static MovementDirective GoTo(double targetX, double speedMultiplier = 1.0) =>
        new(MovementDirectiveKind.GoTo, targetX, speedMultiplier);

    public static MovementDirective JumpTo(double targetX, double targetY, TimeSpan delay = default) =>
        new(MovementDirectiveKind.JumpTo, targetX, 1.0, targetY, delay);
}
