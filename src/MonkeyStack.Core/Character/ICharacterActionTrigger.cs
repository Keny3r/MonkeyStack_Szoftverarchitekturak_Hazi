namespace MonkeyStack.Core.Character;

/// <summary>
/// A Karakter szerepinterfésze teszteléshez (Extension Interface minta): egy unatkozós jelenet azonnali kérése, pl. az
/// OS Mock View gombjairól. Leírás: docs/character_engine/boredom_test_buttons.md és docs/character_engine/jump.md.
/// </summary>
public interface ICharacterActionTrigger
{
    /// <summary>
    /// Kéri a megadott unatkozós jelenetet (<see cref="CharacterActionPhases.IsBoredom"/>). A kérés a szünetet, a súlyt és
    /// az inaktivitási küszöböt figyelmen kívül hagyja, és a futó akciót megszakítja; akkor indul, amikor a karakter a
    /// talajon van, a jelenet elfér, és a felhasználó (akár szimuláltan) legalább egy perce inaktív. Ha ez rövid időn
    /// belül nem teljesül, a kérés elévül; egy újabb kérés felülírja az előzőt. Bármelyik szálról hívható.
    /// </summary>
    /// <returns>Hamis, ha nincs ilyen fajtájú bekapcsolt, betölthető unatkozós akció (a kérés ekkor elvész).</returns>
    bool RequestBoredomScene(CharacterActionKind kind);

    /// <summary>
    /// Kér egy ugrást (<see cref="CharacterActionKind.Jump"/>) egy elérhető másik ablakra vagy a tálcára. A kérés az esélyt
    /// és a szünetet figyelmen kívül hagyja, a futó akciót megszakítja; akkor indul, amikor a karakter a talajon van, és van
    /// elérhető cél. Ha ez rövid időn belül nem teljesül, elévül; egy újabb kérés felülírja az előzőt. Bármelyik szálról hívható.
    /// </summary>
    /// <returns>Hamis, ha nincs bekapcsolt, betölthető ugrás akció (a kérés ekkor elvész).</returns>
    bool RequestJump();
}
