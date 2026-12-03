# Karakter motor – Akciók (és a séta utáni megállás)

Ez a dokumentum a [Karakter motor](./overview.md) két bővítését írja le:

1. **Séta → tétlenség:** a karakter egy véletlen hosszú séta után megáll, és újra tétlenkedik. Eddig csak a platform két széle között járt oda-vissza, és soha nem tért vissza az Idle állapotba.
2. **Akciók:** véletlenszerűen induló, több fázisból álló jelenetek, amelyek egy időre átveszik a karakter mozgását. Ilyen például a kagyló elejtése és visszaszerzése, vagy a medencézés.

Fogalmak: [Szótár](../../README.md#szótár). A fizika és az állapotgép eddigi leírása: [physics.md](./physics.md), [mvc_architecture.md](../mvc_architecture.md#karakter-és-fizika). Az akciók tárolása és validálása: [actions_schema.md](../configuration_engine/actions_schema.md). A szállított vidra karakter: [kagylo.md](../configuration_engine/kagylo.md).

> **Egyeztetés:** a változás három komponenst érint: a Karakter motort, a Konfigurációs motort és a `MonkeyStack.Core`-t. A Core-ban csak új típusok kerültek be, a meglévő szerződések nem változtak. Beolvasztás előtt a komponensek gazdáinak jóvá kell hagyniuk (lásd [Egyeztetendő pontok](#egyeztetendő-pontok)).

---

## 1. Séta → tétlenség

| | Eddig | Most |
|---|---|---|
| Idle → Walking | 2 s után, véletlen irányba | változatlan |
| Walking | a platform széleinél megfordul, a végtelenségig | a széleken ugyanúgy megfordul, de egy véletlen hossz (3–8 s, [`CharacterPhysicsModel.MinWalkDuration` / `MaxWalkDuration`](../../src/CharacterEngine/CharacterPhysicsModel.cs)) után **megáll** |
| Walking → Idle | csak esés/landolás útján | a séta végén közvetlenül; utána újra a teljes 2 s Idle következik |

Az állapotgép a sétahosszt egy beinjektálható függvénytől kapja ([`MovementStateMachine`](../../src/CharacterEngine/StateMachine/MovementStateMachine.cs), `chooseWalkDuration`), ugyanúgy, mint a kezdőirányt. Így a tesztek determinisztikusak maradnak.

```mermaid
stateDiagram-v2
    [*] --> Falling
    Falling --> Idle: landolás
    Idle --> Walking: 2 s után (véletlen irány)
    Walking --> Idle: 3–8 s séta után (új)
    Idle --> Falling: nincs platform
    Walking --> Falling: nincs platform
    Idle --> Dragging: megragadás
    Walking --> Dragging: megragadás
    Falling --> Dragging: megragadás
    Dragging --> Falling: elengedés
```

---

## 2. Akciók

### Fajták és fázisok

Az akció fajtája ([`CharacterActionKind`](../../src/MonkeyStack.Core/Character/CharacterActions.cs)) határozza meg a fázisok sorrendjét. Minden fázishoz a konfiguráció rendel egy [animációs forrást](../../README.md#animációs-forrás).

| Fajta | Kiváltó pillanat | Fázisok |
|---|---|---|
| `PropDrop` (kellék elejtése) | a séta indulása (Idle → Walking) | `Drop` → (kellék nélkül: `EmptyIdle` / `EmptyWalking` / `EmptyFalling` / `EmptyDragging`) → `Startle` → `Run` vagy `Sad` → `PickUp`; a földön fekvő kellék: `Prop` |
| `Pool` (medence) | a tétlenség kezdete (→ Idle) | `Start` → `Loop` (a beállított ideig) → `End` |
| `Jump` (ugrás) | a séta indulása (Idle → Walking), a séta helyett | `Start` → `Loop` (repülés) → `End`: [jump.md](./jump.md) |
| `Sunbathe`, `Hammock` (unatkozás) | a felhasználó legalább `InactivityMinutes` perce inaktív | `Start` → `Loop` → `End` (a függőágynál két pálmafa kellékkel): [boredom.md](./boredom.md) |

Indulási szabályok ([`CharacterActionController`](../../src/CharacterEngine/Actions/CharacterActionController.cs)):

- Egyszerre legfeljebb egy akció fut.
- **Esély:** minden kiváltó pillanatban `ChancePercent` eséllyel indul. Ha több azonos fajtájú akció van, a konfiguráció sorrendjében az első nyertes indul.
- **Szünet:** egy akció a vége után `Cooldown` ideig nem indulhat újra.
- **Változó hossz:** az egyszer lejátszódó fázisok (`Drop`, `Startle`, `PickUp`, `Start`, `End`) az animáció hosszáig tartanak. A változó hosszú szakasz (`PropDrop`: a kellék nélküli gondtalan időszak, `Pool`: az úszás) `MinDuration` és `MaxDuration` közötti véletlen ideig.

### Kellék elejtése (`PropDrop`)

```mermaid
stateDiagram-v2
    [*] --> Dropping: séta indul + esély
    Dropping --> Carefree: elejtette (a kellék a földön marad)
    Carefree --> Startled: véletlen idő után, a talajon
    Startled --> Seeking
    Seeking --> Seeking: más felületen: a legközelebbi pontra sétál, ott Sad
    Seeking --> PickingUp: ugyanazon a felületen odarohant (Run)
    PickingUp --> [*]: a feje fölé emeli, ragyog, utána Idle
```

- **A kellék** ([`PropBody`](../../src/CharacterEngine/Actions/PropBody.cs)) a karakterrel azonos fizikával esik és landol. Ha az ablakot, amelyen fekszik, elmozdítják vagy bezárják, a következő felületre esik. A karaktertől külön, a saját helyén rajzolódik ([`CharacterRenderSnapshot.Props`](../../src/CharacterEngine/Rendering/CharacterRenderSnapshot.cs)).
- **Gondtalan időszak:** a karakter a szokásos módon mozog (tétlenkedik, sétál, leeshet, megfogható), csak kellék nélküli animációkkal.
- **Keresés:**
  - **Ugyanazon a felületen** (a karakter és a kellék ugyanazon a `PlatformSegment`-en): odarohan a sétasebesség `RunSpeedMultiplier`-szeresével (2,2), és felveszi.
  - **Más felületen:** a saját felületén a kellékhez legközelebbi pontra sétál, és ott szomorúan (`Sad`) vár. Ez addig tart, amíg a két felület egy nem lesz. Például a felhasználó odaviszi a karaktert, vagy a kellék leesik a karakter felületére. Ekkor odarohan.
  - **Megfogva vagy esés közben** a kellék nélküli `EmptyDragging` / `EmptyFalling` látszik. Landolás után a keresés folytatódik.
- **Felvétel:** a kellék eltűnik a földről, a karakter a feje fölé emeli (ragyogással), majd tétlenként folytatja. Ha felvétel közben felkapják, a kellék már nála van.

### Medence (`Pool`)

Tétlenül előveszi a medencét (`Start`), egy véletlen ideig úszik benne (`Loop`), majd elpakolja (`End`). Közben helyben áll. Ha leesik vagy megfogják, a jelenet megszakad.

### Megszakítás és újratöltés

- Ha a futó akció eltűnik a konfigurációból (mentés utáni újratöltés, kikapcsolás), azonnal leáll: a kellék eltűnik, a karakter szabadon folytatja.
- Az akció végén és megszakításakor az irányítás mindig visszakerül az állapotgéphez (`MovementDirective.Free`).

---

## Felépítés

| Fájl | Szerep |
|---|---|
| [`Core/Character/CharacterActions.cs`](../../src/MonkeyStack.Core/Character/CharacterActions.cs) | Fajták, fázisok, a kötelező fázisok (`CharacterActionPhases`) és a Karakternek adott leírás (`CharacterActionDefinition`) |
| [`Core/Configuration/ICharacterActionProvider.cs`](../../src/MonkeyStack.Core/Configuration/ICharacterActionProvider.cs) | Az akciók szerepinterfésze: `GetActions()`, `RestartAnimation(...)` |
| [`StateMachine/MovementDirective.cs`](../../src/CharacterEngine/StateMachine/MovementDirective.cs), [`IDirectableMovement.cs`](../../src/CharacterEngine/StateMachine/IDirectableMovement.cs) | Utasítás az állapotgépnek a talajon töltött állapotokra: `Free`, `Hold`, `GoTo(x, sebesség)` |
| [`Actions/CharacterActionController.cs`](../../src/CharacterEngine/Actions/CharacterActionController.cs) | Az akciók indítása és léptetése; a fajták fázissorrendje (`PoolAction`, `PropDropAction`) |
| [`Actions/PropBody.cs`](../../src/CharacterEngine/Actions/PropBody.cs) | A földre tett kellék esése és landolása |
| [`Rendering/RenderManager.cs`](../../src/CharacterEngine/Rendering/RenderManager.cs) | A fizika után lépteti a vezérlőt; a futó akció animációja kerül a pillanatképbe a mozgásanimáció helyett, a kellék a `Props`-ba |
| [`Rendering/CharacterRenderer.cs`](../../src/CharacterEngine/Rendering/CharacterRenderer.cs) | A kellékeket egy saját rétegen, a karakter alatt rajzolja (a réteg csak az első kelléknél kerül a Canvas-ra) |
| [`App.xaml.cs`](../../src/CharacterEngine/App.xaml.cs) | `SharedActionController`: a közös konfigurációval létrehozott vezérlő, a `RenderManager`-nek kell átadni |

```mermaid
flowchart LR
    Loop["IFrameLoop tick"] --> RM["RenderManager"]
    RM -->|"1. Update"| Phys["CharacterPhysicsModel<br/>(MovementStateMachine)"]
    RM -->|"2. Step"| Ctrl["CharacterActionController"]
    Ctrl -->|"Directive: Hold / GoTo / Free"| Phys
    Ctrl -->|"GetActions, RestartAnimation"| Cfg["ICharacterActionProvider<br/>(ConfigurationService)"]
    Ctrl --> Prop["PropBody"]
    RM -->|"3. pillanatkép: akció animáció + Props"| Snap["CharacterRenderSnapshot"]
    Snap --> Rend["CharacterRenderer"]
```

**Bekötés:** a `RenderManager` új, opcionális `actions` paramétert kap. A vezérlő csak akkor fut, ha a fizikai modell irányítható (`IDirectableMovement`), ezért a hamis fizikai modellekkel futó meglévő tesztek változatlanok. A `main` ágon a `RenderManager` még nincs bekötve a futó alkalmazásba. Ahol bekötik, ott az `App.SharedActionController`-t kell átadni neki.

---

## Alkalmazott minták

A [javasolt minták](../patterns.md) közül:

| Minta | Hol |
|---|---|
| **Interceptor** | A `CharacterActionController` a mozgási állapotgép elé ékelődik: a `Directive`-vel átveszi a talajon töltött állapotokat, és felülírja a mutatott animációt. Maga az állapotgép (és a fizika) nem tud az akciókról. |
| **Extension Interface** | Új szerepinterfészek a meglévők bővítése helyett: `ICharacterActionProvider` a Konfigurációs motor felől (az `IConfigurationService` nem változott), `IDirectableMovement` a fizikai modell felől (az `ICharacterPhysicsModel` nem változott). |
| **Component Configurator** | Az akciók adatként, migrációval érkeznek, és mentés után újraindítás nélkül cserélődnek. A futó akció a régi leírással leáll. |
| **Thread-Safe Interface / Monitor Object** | A `GetActions()` egy nem változó pillanatképet ad a Konfigurációs motor zárja alatt. A `RestartAnimation` a szálbiztos `Animation.Restart()`-ot hívja. A vezérlő, mint az állapotgép, csak a `RenderManager` zárja alatt fut. |
| **Active Object** | Az akciókat a meglévő közös `IFrameLoop` lépteti, új szál nem kell. |

---

## Tesztek

- [`MovementStateMachineTests`](../../tests/CharacterEngine.Tests/StateMachine/MovementStateMachineTests.cs): Walking → Idle, a sétahossz tartománya, `Hold` / `GoTo` / `Free`.
- [`CharacterActionControllerTests`](../../tests/CharacterEngine.Tests/Actions/CharacterActionControllerTests.cs): esély, szünet, a medence fázisai, megszakítás megfogással és újratöltéssel, a kellék elejtése ugyanazon és más felületen (a kellék leesik a karakterhez), kellék nélküli húzás.
- [`RenderManagerActionTests`](../../tests/CharacterEngine.Tests/Rendering/RenderManagerActionTests.cs): az akció animációja a pillanatképben, vezérlő nélkül és nem irányítható modellel változatlan.
- [`CharacterActionTests`](../../tests/ConfigurationEngine.Tests/CharacterActionTests.cs): a Konfigurációs motor oldala (lásd [actions_schema.md](../configuration_engine/actions_schema.md)).

---

## Egyeztetendő pontok

1. **Karakter motor** (állapotgép, `RenderManager`, renderelő):
   - Rendben van-e a Walking → Idle átmenet és a 3–8 s-os sétahossz?
   - A [physics.md](./physics.md) „Séta” leírását frissíteni kell. Ezt a meglévő szöveg módosítása helyett itt rögzítettük.
2. **Konfigurációs motor:** az új táblák és a migráció ([actions_schema.md](../configuration_engine/actions_schema.md)), valamint egy későbbi „Akciók” fül a konfigurációs ablakban.
3. **Core:** két új típuscsoport (`CharacterActions.cs`, `ICharacterActionProvider`) és az `Animation.Restart()` metódus. Mind csak bővítés.

### Ismert korlátok

- Az akciók a konfigurációs ablak „Akciók” fülén kapcsolhatók be ([actions_view.md](../configuration_engine/actions_view.md)).
- A fejtetőre igazított overlay-ek akció közben sem követik a fejet (ugyanaz a korlát, mint a mozgásállapotoknál: [default_overlays.md](../configuration_engine/default_overlays.md#ismert-korlátok)).
- A `main` ágon a `RenderManager` nincs bekötve a futó alkalmazásba. Ezen az ágon ideiglenesen be van kötve ([boredom.md, „Ideiglenes bekötés”](./boredom.md#ideiglenes-bekötés-appxamlcs)).
