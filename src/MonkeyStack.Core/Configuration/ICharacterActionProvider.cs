namespace MonkeyStack.Core.Configuration;

using MonkeyStack.Core.Animation;
using MonkeyStack.Core.Character;
using MonkeyStack.Core.Events;

/// <summary>
/// A Konfigurációs motor szerepinterfésze a karakter akcióihoz (Extension Interface minta): a meglévő
/// <see cref="IConfigurationService"/> szerződés változatlan marad, a Karakter ezt külön kapja meg. A változásról a
/// <see cref="IConfigurationService.ConfigurationChanged"/> szól (ugyanaz a szolgáltatás valósítja meg mindkettőt).
/// Leírás: docs/character_engine/actions.md.
/// </summary>
public interface ICharacterActionProvider
{
    /// <summary>
    /// A futó konfiguráció bekapcsolt, betölthető akciói. Ugyanazt a (nem változó) listát adja, amíg a konfiguráció nem
    /// változik; bármelyik szálról hívható. Az első betöltés előtt üres.
    /// </summary>
    IReadOnlyList<CharacterActionDefinition> GetActions();

    /// <summary>
    /// Az akció egyik animációját az első képkockájától indítja újra (egy fázis kezdetén, hogy az egyszer lejátszódó
    /// fázis elejétől látszódjon). Csak a <see cref="GetActions"/> által adott animációkra hat; bármelyik szálról hívható.
    /// </summary>
    void RestartAnimation(IAnimation animation);

    /// <summary>
    /// A megadott metrikára szóló szabályok overlay animációi (pl. az inaktivitásé: az „Unatkozás” overlay), hogy a
    /// Karakter egy jelenet alatt elrejthesse őket. Ugyanazok a példányok, mint az
    /// <see cref="IConfigurationService.GetOverlayAnimations"/> listájában; bármelyik szálról hívható.
    /// </summary>
    IReadOnlyCollection<IAnimation> GetOverlayAnimationsFor(Metric metric);
}
