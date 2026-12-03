namespace MonkeyStack.Core.Character;

/// <summary>
/// A Karakter karácsonyi módjának szerepinterfésze teszteléshez (Extension Interface minta): a hógolyós jelenet és a
/// havazás azonnali kérése, pl. az OS Mock View gombjairól. Leírás: docs/character_engine/christmas.md.
/// </summary>
public interface IChristmasTrigger
{
    /// <summary>Igaz, ha a mai dátum a karácsonyi időszakba esik (december–január).</summary>
    bool IsChristmasSeason { get; }

    /// <summary>
    /// Kéri a hógolyós jelenetet (hóvihar, hógolyógyúrás, dobás a képernyő közepe felé). Akkor indul, amikor a karakter a
    /// talajon áll, és nem fut más akció; ha ez 30 másodpercen belül nem teljesül, a kérés elévül. Az időszaktól függetlenül
    /// működik. Bármelyik szálról hívható.
    /// </summary>
    void RequestSnowballScene();

    /// <summary>Azonnal elindít egy enyhe havazást (az időszaktól függetlenül). Bármelyik szálról hívható.</summary>
    void RequestSnowfall();
}
