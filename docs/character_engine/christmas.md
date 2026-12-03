# Karakter motor – Karácsonyi mód (mikulássapka, havazás, hógolyó)

December 1-től január 31-ig a [Screenmate (Karakter)](../../README.md#screenmate-karakter) karácsonyi módban van. Fogalmak: [Szótár](../../README.md#szótár). Kapcsolódik: [akciók](./actions.md), [unatkozós jelenetek](./boredom.md), [alkalmazás host](./app_host.md).

---

## Mit látni

| Elem | Mikor | Mit csinál |
|---|---|---|
| **Mikulássapka** | egész időszakban | a karakter fején ül, minden pózban a fejtetőn (séta, medence, függőágy, esés), tükrözve, ha balra néz. Lógás (megragadás) és a kagyló feje fölé emelése közben nincs sapka. |
| **Enyhe havazás** | időnként: az első 20–60 s után, aztán 3–8 percenként, 40–90 s-ig | apró pelyhek az összes monitoron, lengedezve; az elején és a végén 5 s alatt erősödik, illetve gyengül. |
| **Hógolyós jelenet** | tétlenség kezdetén 8% eséllyel, legfeljebb 6 percenként | lásd lent. |

### A hógolyós jelenet

1. **Megfordul** a képernyő közepe felé, ha háttal áll neki (pár lépés arra).
2. **Hóvihar** (4 s): hirtelen erősen havazni kezd a karakter monitorán, és a hó a karakter lába elé hullik (legfeljebb 9 px vastag réteg a felületén, ±150 px).
3. **Gyúrás** (2,8 s): a mancsai között egyre nagyobb hógolyót gyúr.
4. **Dobás**: hátralendíti a karját, és a munkaterület közepe felé dobja a hógolyót.
5. **Repülés** (0,85 s): a hógolyó ívben repül, és egyre nagyobb, mintha a felhasználó felé jönne (a sugara 1/(1 − k·t) szerint nő, a végén a hófolt negyede).
6. **Csattanás**: a képernyőn egy kör alakú, csomós szélű hófolt terül szét (a képernyő rövidebb oldalának 30%-a sugarú, kicsit túllőve), körülötte fröccsenésekkel. **2 másodpercig** takar.
7. **Lefolyás** (1,8 s): a folt lecsúszik, megnyúlik, alul csíkokban lecsorog, és elhalványul. Közben a karakter nevet.
8. A jelenet után a felületen lévő hó 25 s alatt elolvad.

Ha a karaktert közben megfogják vagy leesik, vagy egy [akció](./actions.md) indul, a jelenet megszakad. A már elrepült hógolyó ilyenkor is célba ér.

## Felépítés

| Osztály | Feladat |
|---|---|
| [`ChristmasDirector`](../../src/CharacterEngine/Seasonal/ChristmasDirector.cs) | Az időszak, a havazás, a jelenet és a sapka helye. Lépésenként egy megváltoztathatatlan [`ChristmasFrame`](../../src/CharacterEngine/Seasonal/ChristmasFrame.cs)-et ad. |
| [`PoseCatalog`](../../src/CharacterEngine/Seasonal/PoseCatalog.cs) | Felismeri a képkockát (melyik karakter, melyik póz), és megadja, hová kerül a sapka. |
| [`SnowballSceneAnimations`](../../src/CharacterEngine/Seasonal/SnowballSceneAnimations.cs) | Egy karakter saját képsorai a jelenethez (Kagylónál: gyúrás, dobás, nevetés). |
| [`ChristmasRenderer`](../../src/CharacterEngine/Rendering/ChristmasRenderer.cs) | Kirajzolás saját rétegekre: a hó a karakter mögé, a sapka az overlay-ek fölé, a pelyhek és a hógolyó fölé, a hófolt legfelülre. A WPF elemeket újrahasznosítja. |

A [`RenderManager`](../../src/CharacterEngine/Rendering/RenderManager.cs) a fizika és az akciók után lépteti a `ChristmasDirector`-t (7. lépés), és a `ChristmasFrame` a [`CharacterRenderSnapshot`](../../src/CharacterEngine/Rendering/CharacterRenderSnapshot.cs) `Christmas` mezőjében jut a UI szálra. Az [`App`](../../src/CharacterEngine/App.xaml.cs) hozza létre (`SharedChristmasDirector`).

### A sapka helye

Az [overlay-ek](../../README.md#környezeti-konfigurálható-állapot) a karakter álló pózához vannak rajzolva, ezért négykézláb vagy a medencében rossz helyen lennének. A sapka ezért pózonként kapja a helyét:

- Az [`assets/christmas/poses.json`](../../assets/christmas/poses.json) minden szállított képkockához (Kagyló v1, v2, az akciók, a karácsonyi képsorok és Mangó) megadja a fejtetőt (a képkocka méretéhez viszonyítva), a sapka dőlését és méretét. Fejjel lefelé lógó pózon nincs sapka.
- A képkockát egy 16×16-os átlátszósági lenyomat alapján ismeri fel, ezért bármelyik animációs objektum és bármilyen méretre skálázott képkocka esetén működik. Az eredményt képkockánként megjegyzi.
- Ismeretlen képkockán (pl. egy saját karakter) nincs sapka.

A fájlt és a sapka képét ([`mikulassapka.png`](../../assets/christmas/mikulassapka.png)) egy rajzoló szkript állítja elő a képkockákból. Ha a karakter képei változnak, a szkriptet újra kell futtatni.

### Saját képsorok

Kagyló gyúrás, dobás és nevetés képsorai: [`assets/characters/kagylo/v2/christmas`](../../assets/characters/kagylo/v2/christmas) (`gyur`, `dob`, `nevet`, 10 képkocka/s). A hógolyót nem a képkockák tartalmazzák, hanem a karácsonyi mód rajzolja, hogy nőhessen és elrepülhessen. A helye a képkockákon (a mancsban) a `SnowballSceneAnimations`-ben van. Saját képsor nélküli karakter (pl. Mangó) a saját animációival játssza a jelenetet, a hógolyó a teste előtt nő.

## Kipróbálás

Az [OS Mock View](../os_event_engine/overview.md#megjelenítés) (tálcaikon → OS teszt) két gombja:

| Gomb | Mit csinál |
|---|---|
| **Hógolyó** | azonnal kéri a hógolyós jelenetet (30 s-ig vár, ha a karakter épp esik vagy akció fut) |
| **Havazás** | azonnal egy percig enyhén havazik |

Mindkettő időszakon kívül is működik, de akkor nincs sapka. A gombok a Core-beli [`IChristmasTrigger`](../../src/MonkeyStack.Core/Character/IChristmasTrigger.cs) szerepinterfészen át érik el a karaktert.

## Alkalmazott minták ([patterns.md](../patterns.md))

| Minta | Hol |
|---|---|
| **Interceptor** | A `ChristmasDirector` a mozgási állapotgép és az akciók után ékelődik be: a jelenet alatt a `Directive`-vel megállítja a karaktert, és lecseréli az animációját. Az állapotgép nem tud róla. |
| **Half-Sync/Half-Async** | A szimuláció a léptető szálán számol, a UI szál csak a megváltoztathatatlan `ChristmasFrame`-et rajzolja ki. |
| **Extension Interface** | Az OS motor csak az `IChristmasTrigger`-t ismeri, a Karakter motort nem. |
| **Active Object** | A gombok csak leadják a kérést, a jelenet a léptető szálán, a következő lépésben indul. |
| **Component Configurator** | Az `App` köti össze a `ChristmasDirector`-t a `RenderManager`-rel és az OS Mock View-val. |

## Tesztek

- [`ChristmasDirectorTests`](../../tests/CharacterEngine.Tests/Seasonal/ChristmasDirectorTests.cs): az időszak, a sapka helye és tükrözése, az önálló és a kért havazás, a jelenet fázisai, a megfordulás, a saját képsorok, a megszakítás és a véletlen indulás.
- [`PoseCatalogTests`](../../tests/CharacterEngine.Tests/Seasonal/PoseCatalogTests.cs): a szállított katalógus felismeri Kagylót (átméretezve is) és Mangót; lógó pózon nincs sapka, nem karakter képet nem ismer fel.
- [`ChristmasButtonsTests`](../../tests/OsEventEngine.Tests/ChristmasButtonsTests.cs): a Mock View gombjai.
