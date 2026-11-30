# Unatkozós jelenetek kérése az OS Mock View-ból

Az [unatkozós jelenetek](./boredom.md) kipróbálásához az [OS Mock View](../os_event_engine/overview.md#megjelenítés) két gombot kap a presetek mellé. Fogalmak: [Szótár](../../README.md#szótár).

| Gomb | Jelenet |
|---|---|
| **Unatkozás: pálmafás** | `Hammock` (függőágy) |
| **Unatkozás: medencés** | `Sunbathe` (napozás) |

## Működés

1. A gomb először a kérést adja le ([`ICharacterActionTrigger`](../../src/MonkeyStack.Core/Character/ICharacterActionTrigger.cs)), utána állít be 30 perc szimulált inaktivitást, mint az „Unatkozás” preset. Így mire az inaktivitás a [karakterhez](../../README.md#screenmate-karakter) ér, már a kért jelenet indul, nem egy véletlenszerűen választott.
2. A vezérlő ([`CharacterActionController`](../../src/CharacterEngine/Actions/CharacterActionController.cs)) a futó akciót megszakítja, és a szünetet, a súlyt és a küszöböt figyelmen kívül hagyja.
3. Ha a karakter esik, fogják, vagy a függőágy nem fér el a [felületen](../../README.md#ablakperem-járható-felület), a kérés legfeljebb 30 másodpercig vár, utána elévül. A felület szélén a karakter előbb odasétál, ahol a fák elférnek.
4. A jelenet a szokásos módon ér véget: a beállított idő után, vagy ha az inaktivitás a küszöb (vagy ha az indulásnál kisebb volt, akkor az indulási érték) alá esik, pl. **Mind élő**.

A gombokhoz az akciónak bekapcsolva kell lennie ([„Akciók” fül](../configuration_engine/actions_view.md)). Ha nincs, az ablak alján felirat jelzi. Önálló futásnál (karakter nélkül) a gombok szürkék.

## Alkalmazott minták ([patterns.md](../patterns.md))

| Minta | Hol |
|---|---|
| **Extension Interface** | Az OS motor csak a Core-beli `ICharacterActionTrigger` szerepinterfészt ismeri, a Karakter motort nem. A `MainWindow` konstruktora nem változott: a host az `ActionTrigger` tulajdonságot állítja be. |
| **Component Configurator** | Az `App` köti össze a vezérlőt az ablakkal. |
| **Active Object** | A kérés és a végrehajtás szétválik: a UI szál csak leadja a kérést, a jelenet a léptető szálán, a következő lépésben indul. |

## Tesztek

- [`BoredomSceneTests`](../../tests/CharacterEngine.Tests/Actions/BoredomSceneTests.cs): kért jelenet szünetben és a küszöb alatt, várakozás az inaktivitásra, futó akció megszakítása, elévülés, elutasítás.
- [`ViewModelTests`](../../tests/OsEventEngine.Tests/ViewModelTests.cs): a kérés és a szimuláció sorrendje, elutasított kérés, karakter nélküli futás.
