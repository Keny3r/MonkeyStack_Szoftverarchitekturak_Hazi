## Konfigurációs motor – Akciók tárolása és validálása

Ez a dokumentum a [konfigurációs séma](./schema.md) bővítése a karakter **akcióival**: véletlenszerűen induló, több fázisból álló jelenetekkel (pl. kagyló elejtése, medencézés). Az akciók működése a Karakter motorban: [actions.md](../character_engine/actions.md). Fogalmak: [Szótár](../../README.md#szótár).

---

### Táblák

```mermaid
erDiagram
    AnimationSource ||--o{ CharacterActionAnimation : "fázis animációja"
    CharacterAction ||--|{ CharacterActionAnimation : "fázisai"

    CharacterAction {
        int Id PK
        text Name
        bool IsEnabled
        text Kind "PropDrop | Pool | Sunbathe | Hammock | Jump"
        int ChancePercent
        int CooldownSeconds
        int MinDurationSeconds
        int MaxDurationSeconds
        int InactivityMinutes
        real FramesPerSecond
    }
    CharacterActionAnimation {
        int CharacterActionId PK, FK
        text Phase PK "Drop | Startle | Run | Sad | PickUp | Prop | Empty* | Start | Loop | End | LeftProp | RightProp"
        int AnimationSourceId FK
    }
```

#### `CharacterAction` – [`Model/CharacterAction.cs`](../../src/ConfigurationEngine/Model/CharacterAction.cs)

| Mező | Típus | Érvényes érték |
|---|---|---|
| `Id` | int | automatikus; új, még nem mentett akciónál negatív ideiglenes azonosító ([Ideiglenes azonosítók](./implementation.md#ideiglenes-azonosítók)) |
| `Name` | text | 1–64 karakter |
| `IsEnabled` | bool | a kikapcsolt akció tárolódik, de nem indul |
| `Kind` | enum | `PropDrop`, `Pool`, `Sunbathe`, `Hammock`, `Jump` ([`CharacterActionKind`](../../src/MonkeyStack.Core/Character/CharacterActions.cs)) |
| `ChancePercent` | int | 0–100: az indulás esélye minden kiváltó pillanatban; unatkozós fajtánál (`Sunbathe`, `Hammock`) a súlya az unatkozós akciók közötti választásban |
| `InactivityMinutes` | int | unatkozós fajtánál 1–1440: ennyi perc felhasználói inaktivitás után indul ([boredom.md](../character_engine/boredom.md)); más fajtánál nincs szerepe |
| `CooldownSeconds` | int | 0–3600: a vége után ennyi ideig nem indul újra |
| `MinDurationSeconds`, `MaxDurationSeconds` | int | 1–600, `Min ≤ Max`: a változó hosszú szakasz (`PropDrop`: kellék nélküli időszak, `Pool`: úszás) |
| `FramesPerSecond` | real | 1–60: az akció összes animációjának sebessége |

#### `CharacterActionAnimation`

A fajta **minden kötelező fázisához pontosan egy** sor tartozik ([`CharacterActionPhases.For`](../../src/MonkeyStack.Core/Character/CharacterActions.cs)), más fázishoz nem:

| Fajta | Kötelező fázisok |
|---|---|
| `PropDrop` | `Drop`, `Startle`, `Run`, `Sad`, `PickUp`, `Prop`, `EmptyIdle`, `EmptyWalking`, `EmptyFalling`, `EmptyDragging` |
| `Pool`, `Sunbathe`, `Jump` | `Start`, `Loop`, `End` |
| `Hammock` | `Start`, `Loop`, `End`, `LeftProp`, `RightProp` |

Az akció törlése a fázisanimációit is törli (`CASCADE`). A forrás viszont nem törölhető, amíg egy akció használja (`RESTRICT`). A konfigurációs ablak Források fülén a „Használja” oszlop ezt `Akció: <név>` formában mutatja.

---

### Validálás és betöltés

A [`ConfigurationValidator`](../../src/ConfigurationEngine/Validation/ConfigurationValidator.cs) új eleme a `ConfigurationItemKind.CharacterAction`. A hiba kulcsa az akció `Id`-ja (vagy `#index`). A szabályok a fenti táblákban vannak, ezen felül:

- ismeretlen `Kind`;
- más fajtájú, ismétlődő vagy hiányzó fázis;
- nem létező forrás.

Betöltéskor (a [schema.md](./schema.md#validálás) szabályai szerint) a hibás akció kimarad, és megjelenik a kihagyott elemek között („Akció”). Ugyanez történik akkor is, ha valamelyik fázisa érvénytelen forrásra hivatkozik. A futó konfiguráció ([`AnimationSetBuilder`](../../src/ConfigurationEngine/Runtime/AnimationSetBuilder.cs)) csak a bekapcsolt akciókat építi fel. Ha valamelyik fázis forrása nem tölthető be, az egész akció kimarad, mert félig nem játszható le. Minden fázis saját `Animation` példányt kap (a képkockák forrásonként közösek), hogy a Karakter az egyszer lejátszódó fázisokat az elejükről indíthassa (`RestartAnimation`).

---

### Szállított akciók (migráció)

Az [`AddCharacterActions`](../../src/ConfigurationEngine/Storage/Migrations/) migráció létrehozza a táblákat. Az `AddBoredomActions` hozzáadja az `InactivityMinutes` oszlopot, a 127–134. forrást és a 3–4. akciót, az `AddJumpAction` pedig a 135–137. forrást és az 5. akciót. Ezen felül felveszi Kagyló, a szállított vidra karakter forrásait (101–126) és két akcióját, **kikapcsolva** ([`KagyloDefaults`](../../src/ConfigurationEngine/Model/KagyloDefaults.cs)):

| Id | Név | Fajta | Esély | Szünet | Időtartam |
|---|---|---|---|---|---|
| 1 | Kagylóelhagyás | `PropDrop` | 15 % | 60 s | 5–20 s kagyló nélkül |
| 2 | Medencézés | `Pool` | 20 % | 90 s | 6–12 s úszás |
| 3 | Napozás (unatkozás) | `Sunbathe` | 5 perc inaktivitás, súly 50 | 60 s | 120–180 s |
| 4 | Függőágy (unatkozás) | `Hammock` | 5 perc inaktivitás, súly 50 | 60 s | 120–180 s |
| 5 | Ugrás másik ablakra | `Jump` | 25 % | 15 s | nincs szerepe ([jump.md](../character_engine/jump.md)) |

Azért kikapcsolva, mert Kagyló képeit használják, az alapkarakter pedig Mangó. A képek és a bekapcsolás leírása: [kagylo.md](./kagylo.md).

A forrásazonosítók szándékosan nagyok (101-től). Az SQLite a következő generált azonosítót a legnagyobb meglévő után adja, így a felhasználó saját forrásai nem ütköznek velük.

---

### Alkalmazott minták

- **Component Configurator:** az akciók adatként érkeznek, és mentés után újraindítás nélkül cserélődnek, mint a szabályok.
- **Extension Interface:** a [`ConfigurationService`](../../src/ConfigurationEngine/ConfigurationService.cs) új szerepinterfészt valósít meg ([`ICharacterActionProvider`](../../src/MonkeyStack.Core/Configuration/ICharacterActionProvider.cs)). Az `IConfigurationService` szerződés nem változott.
- **Wrapper Facade:** a Karakter kész, skálázott, léptetett animációkat kap fázisonként, az EF Core-t és a fájlokat nem látja.
- **Monitor Object / Thread-Safe Interface:** a `GetActions()` a motor zárja alatt adja az aktuális (nem változó) pillanatképet.

---

### Továbbfejlesztés

- Az „Akciók” fül ([actions_view.md](./actions_view.md)) bővítése fázisonkénti forrással és előnézettel.
- Akciók indítása metrikára is (pl. medence csak CPU > 60 %-nál), a [szabályok feltételeivel](./schema.md#3-behaviorrule--viselkedési-szabály).
- Karakterprofilok: a mozgási animációk, az overlay-ek és az akciók együttes váltása (pl. Mangó ↔ Kagyló).
