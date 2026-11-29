# Karakter motor – Unatkozós jelenetek (napozás, függőágy)

Ez a dokumentum az [akciók](./actions.md) bővítése: a [Screenmate (Karakter)](../../README.md#screenmate-karakter) unatkozik, ha a felhasználó egy ideje inaktív, és ilyenkor egy hosszabb jelenetbe kezd. A jelenet felhasználói aktivitásra véget ér. A [rendszeresemény](../../README.md#rendszeresemény--metrika-os-check) az OS motor inaktivitás-metrikája (perc). Fogalmak: [Szótár](../../README.md#szótár). A beállításuk: [Akciók fül](../configuration_engine/actions_view.md). A képek: [kagylo.md](../configuration_engine/kagylo.md#unatkozás-képei-v2actions).

---

## Jelenetek

| Fajta | Mit csinál | Fázisok |
|---|---|---|
| `Sunbathe` (napozás) | Előveszi a medencét, napszemüvegben hanyatt fekszik benne, a kagyló az ölében | `Start` → `Loop` → `End` |
| `Hammock` (függőágy) | Két pálmafa közé kifeszít egy függőágyat, és alszik benne hintázva | `Start` → `Loop` → `End`, kellékek: `LeftProp`, `RightProp` |

- A pálmafák **két külön kellék** a karakter két oldalán. A karakter mérete nem változik: a függőágy és a kötelek a karakter képén belül vannak, a fák törzse a kép két szélére esik (a karakter szélességének 0,47-szerese a talpponttól).
- A fáknak hely kell a felületen (a lombbal együtt a szélesség 0,59-szerese mindkét oldalon). Kezdés előtt a karakter odasétál, ahol elférnek. Ha a felület sehol sem elég széles, a függőágy nem választható, ilyenkor a napozás jön.

## Indulás, hossz, vége

[`CharacterActionController`](../../src/CharacterEngine/Actions/CharacterActionController.cs), `BoredomSceneAction`:

1. **Indulás:** ha a felhasználó legalább `InactivityMinutes` perce inaktív (alapból 5, mint az „Unatkozás” szabálynál), a karakter a talajon van, és nem fut más akció. Állapotváltásra nem vár, bármelyik lépésben indulhat.
2. **Választás:** a bekapcsolt unatkozós akciók közül a súlyuk (`ChancePercent`) arányában választ. A 0 súlyút sosem választja.
3. **Hossz:** a középső szakasz (`Loop`) `MinDuration`–`MaxDuration` ideig tart (alapból **120–180 s**).
4. **Vége felhasználói aktivitásra:** ha az inaktivitás a küszöb alá esik (az OS motor 0-t küld, amint a felhasználó megmozdul), rögtön a `End` fázis jön (pl. leereszti a medencét, kiugrik a függőágyból). Ha még csak odasétál a fák helyére, a jelenet el sem kezdődik.
5. **Megszakítás:** ha megfogják vagy leesik, a jelenet azonnal megszakad, a fák eltűnnek.
6. **Szünet:** a vége után a `Cooldown` ideig (alapból 60 s) semmilyen unatkozós jelenet nem indul. A szünet közös, így nem jön rögtön a másik jelenet.

## Az „Unatkozás” overlay

Unatkozás alatt az inaktivitás szabályainak [overlay-e](../configuration_engine/default_overlays.md#overlay-ek-és-régiók) (Kagylónál a tengeri csillag jobb felül, Mangónál az „Unatkozás”) **csak séta közben** látszik. A jelenet alatt és tétlenül el van rejtve.

- Ez csak akkor érvényes, ha van bekapcsolt unatkozós akció. Különben az overlay a szokásos módon látszik.
- A vezérlő a `ActionFrame.HiddenOverlays`-ben adja meg, mit kell elrejteni. A `RenderManager` ezeket kiveszi a pillanatkép overlay-ei közül.
- A rejtendő animációkat a Konfigurációs motor adja (`ICharacterActionProvider.GetOverlayAnimationsFor(Metric.Inactivity)`): a megadott metrikára szóló bekapcsolt szabályok overlay-ei.

## Kipróbálás

Ezen az ágon a `RenderManager` ideiglenesen be van kötve a futó alkalmazásba (`App.OnStartup`, lásd lent), mert a `main` ágon még semmi nem rajzolja ki a karaktert.

1. Indítsd el a `CharacterEngine` projektet. A karakter a képernyő közepén leesik az első felületre.
2. **Jobb kattintás a karakteren → Beállítások…**
   - **Karakter fül:** válaszd a `Kagyló v2 – …` forrásokat.
   - **Akciók fül:** kapcsold be, amit látni szeretnél, és mentsd.
3. Az 5 perc kivárása helyett: **jobb kattintás → OS események…**, és az inaktivitást állítsd szimuláltra (pl. 10 perc). Amikor visszaállítod 0-ra, a jelenet véget ér.

## Ideiglenes bekötés (`App.xaml.cs`)

A [overlay_window.md](./overlay_window.md#overlay-ablak) szerint a bekötés az integrációs PR feladata. Hogy az akciókat ki lehessen próbálni, ezen az ágon ideiglenesen elvégeztük:

- `App.xaml`: `StartupUri` helyett `ShutdownMode="OnExplicitShutdown"`.
- Konstruktor: a `ConfigurationService.InitializeAsync()` betölti a tárolt konfigurációt. A szolgáltatás konstruktora nem végez I/O-t, ezért enélkül a karakternek a következő mentésig se animációja, se akciója nincs.
- `OnStartup`: a `MainWindow`-t az `OverlayWindowHost` állítja be. A `RenderManager` megkapja az OS motor platformjait, az egérbemenetet és az akcióvezérlőt, és a közös léptetőre lép. Az OS figyelő elindul.
- A karakteren jobb kattintással nyíló menü: Beállítások, OS események, Kilépés.
- `OnExit`: minden leáll.

**Egyeztetendő a Karakter motor felelőseivel:** ezt megtartjuk-e, vagy az integrációs PR a saját megoldásával felülírja.

## Alkalmazott minták ([patterns.md](../patterns.md))

| Minta | Hol |
|---|---|
| **Interceptor** | A jelenet a mozgási állapotgép elé ékelődik (`Directive`: odasétál, megáll). Az állapotgép nem tud róla. Az overlay-ek elrejtése is a pillanatkép előállítása előtt, a `RenderManager`-ben történik, a koordinátor változatlan. |
| **Strategy** | `BoredomSceneAction` a `PoolAction` és a `PropDropAction` mellett: fajtánként saját fázissorrend. |
| **Extension Interface** | A `GetOverlayAnimationsFor` az `ICharacterActionProvider` bővítése. Az `IConfigurationService` nem változik. |
| **Component Configurator** | A küszöb, a súly, a szünet és a hossz a konfigurációból jön, és mentés után újraindítás nélkül cserélődik. |
| **Half Sync / Half Async** | Az inaktivitás az OS motor eseményeként érkezik (a koordinátor regiszterébe). A vezérlő a léptető szálán, a `RenderManager` zárja alatt olvassa. |

## Tesztek

- [`BoredomSceneTests`](../../tests/CharacterEngine.Tests/Actions/BoredomSceneTests.cs):
  - a küszöb, a napozás teljes menete és a szünet;
  - korai vége felhasználói aktivitásra, megszakítás megfogásra;
  - a pálmafák helye, odasétálás a felület széléről, túl keskeny felület;
  - súly szerinti választás;
  - az overlay elrejtése jelenet közben és tétlenül, megjelenítése séta közben.
- [`RenderManagerActionTests`](../../tests/CharacterEngine.Tests/Rendering/RenderManagerActionTests.cs): a pillanatképből kimarad az unatkozás overlay-e, és benne van a két fa.

## Ismert korlátok

- A futó alkalmazásban csak az indulást ellenőriztük (25 s hiba nélkül). A jeleneteket, a menüt és a kattintás-áteresztést még kézzel ki kell próbálni.
- Az inaktivitás percben érkezik, így a küszöb percre pontos, és a felhasználó visszatérését az OS motor mintavételezési gyakorisága (alapból 2 s) késlelteti.
- A pálmafák nem ütköznek semmivel. Ha a felület a jelenet alatt eltűnik, a karakter leesik, és a jelenet megszakad.
