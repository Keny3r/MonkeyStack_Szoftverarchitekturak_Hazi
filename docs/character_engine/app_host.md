# Karakter motor – Alkalmazás host (a komponensek összekötése)

Ez a dokumentum az alkalmazás belépési pontját írja le: az [`App`](../../src/CharacterEngine/App.xaml.cs) osztályt, amely egyetlen folyamatban, közös memóriában példányosítja és összeköti a három komponenst ([Konfigurációs motor](../components.md#konfigurációs-motor), [OS esemény értesítő motor](../components.md#os-esemény-értesítő-motor), [Animációs motor](../components.md#animációs-motor)), elindítja és leállítja őket, és tálcaikont ad a felhasználónak. Az elvet az [MVC terv „Alapelvek” fejezete](../mvc_architecture.md#alapelvek-közös-modell-és-független-view-k) rögzíti; ez a dokumentum a megvalósítást írja le.

Kapcsolódó források:
- Fogalmak: [Szótár](../../README.md#szótár)
- Architektúrális minták: [patterns.md](../patterns.md)
- A host-tól elvárt lépések: [Konfigurációs motor – szerkesztő](../configuration_engine/editor.md), [OS motor terv, 0. fejezet és M8](../os_event_engine/plan.md)
- A Karakter View részei: [Fizika és mozgási állapotgép](./physics.md), [Overlay ablak és egérbemenet](./overlay_window.md)

A döntéseknél jelöljük, mi jön a csapat tervéből (**terv**), és mi a megvalósítás saját döntése (**döntés**).

---

## Felépítés

| Fájl | Szerep |
|---|---|
| [`App.xaml`](../../src/CharacterEngine/App.xaml) | Nincs `StartupUri` (az ablakot az `OnStartup` hozza létre); `ShutdownMode="OnExplicitShutdown"`. |
| [`App.xaml.cs`](../../src/CharacterEngine/App.xaml.cs) | A közös objektumok létrehozása, indítás, leállítás, a tálcamenüből nyitott ablakok kezelése. |
| [`Windowing/TrayMenu.cs`](../../src/CharacterEngine/Windowing/TrayMenu.cs) | Tálcaikon menüvel: Beállítások, OS események (teszt), Kilépés. |
| [`MainWindow.xaml.cs`](../../src/CharacterEngine/MainWindow.xaml.cs) | A Karakter View ablaka; az `OverlayWindowHost` kapja meg a megjelenítése előtt. |

A közös objektumok (a konstruktorban jönnek létre): `OsEventNotifier`, `FrameLoop` (közös léptető), `ConfigurationService`, `OsEventMonitorService`, `CharacterEventCoordinator`, `CharacterPhysicsModel`. A publikus tulajdonságok a Core-interfészeket adják ki (pl. `IConfigurationService`, `ICharacterPhysicsModel`); a host a konkrét típusokat privát mezőben tartja, mert a `ConfigurationService` további interfészeire (`IPollingSettingsProvider`, `IConfigurationEditor`) és a fizika `SetPosition`-jére is szüksége van (**döntés**).

---

## Indítás

```mermaid
sequenceDiagram
    participant App
    participant OS as OsEventMonitorService
    participant Cfg as ConfigurationService
    participant View as MainWindow + OverlayWindowHost
    participant RM as RenderManager
    participant Tray as TrayMenu

    Note over App: konstruktor: közös objektumok, FrameLoop.Start(),<br/>a koordinátor feliratkozik az OS eseményekre
    App->>OS: UsePollingSettings(Cfg)
    App->>OS: Start()
    App->>View: MainWindow létrehozása, átadás a hostnak (Show előtt)
    App->>App: fizika.SetPosition(a fő monitor teteje, középen)
    App->>RM: létrehozás (fizika, koordinátor, renderelő, platformok, egér)
    App->>RM: AttachToRendering(host.Canvas), AttachToFrameLoop(FrameLoop)
    App->>View: Show()
    App->>Tray: Show(), indítási értesítés
    App->>Cfg: await InitializeAsync()
```

- **A koordinátor feliratkozása megelőzi az OS motor indítását** (**terv**, [OS motor terv, 0. fejezet](../os_event_engine/plan.md#0-tldr--agenteknek-és-csapattagoknak)), így a kezdeti pillanatkép nem vész el. A `Start()` az `OnStartup`-ban fut, így az események a UI szál `SynchronizationContext`-jére érkeznek.
- **A mintavételezést a Konfigurációs motor adja** (`UsePollingSettings`, **terv**). A betöltés után a szolgáltatás a `PollingSettingsChanged` eseménnyel jelez, ezért a hívás a betöltés előtt is helyes (**döntés**).
- **A Karakter View** a [#19 review](https://github.com/Keny3r/MonkeyStack_Szoftverarchitekturak_Hazi/pull/19) terve szerint: a `MainWindow`-t a megjelenítése előtt az `OverlayWindowHost` kapja meg (**terv**).
- **A kezdőpozíció** a fő monitor munkaterületének teteje, középen (`SystemParameters.WorkArea`, **döntés**); innen a karakter leesik az első ablakperemre vagy a tálcára. A [szálkezelési szabály](./physics.md#szálkezelés) miatt a léptetőhöz kötés **előtt** állítjuk be.
- **A konfiguráció betöltése** a végén, aszinkron fut. Amíg tart, a karakter animáció nélkül (láthatatlanul) esik; utána a `ConfigurationChanged` frissíti a koordinátort. Ha a betöltés nem sikerül (pl. zárolt adatbázis), üzenetablak jelzi, és az alkalmazás animációk nélkül fut tovább (**döntés**).

---

## Tálcaikon és ablakok

Az overlay ablak nincs a tálcán és az Alt-Tab listában, és nem kap fókuszt ([Overlay ablak](./overlay_window.md#overlay-ablak)), ezért az alkalmazás egyetlen belépési pontja a tálcaikon (**döntés**).

- **Menü:** Beállítások (a konfigurációs ablak; dupla kattintás az ikonon is ezt nyitja), OS események (teszt) (az OS Mock View), Kilépés.
- **Megvalósítás:** a WinForms `NotifyIcon` csomagolása (Wrapper Facade), mert a WPF-ben nincs tálcaikon. A projektben ezért be van kapcsolva a `UseWindowsForms`, de a WinForms és a `System.Drawing` globális importja ki van kapcsolva, mert ütközne a WPF neveivel (`Application`, `MessageBox`, `Brushes`).
- **Ikon:** a karakter szállított Idle animációjának első képkockája, hogy a tálcán felismerhető legyen; ha nem olvasható, a Windows általános alkalmazásikonja.
- **Indítási értesítés:** a Windows az új tálcaikonokat gyakran a rejtett ikonok („^”) közé teszi, és ezt programból nem lehet megváltoztatni, ezért indításkor egy értesítés megmutatja, hol érhető el a menü.
- **Ablakok:** mindkét ablakból egyszerre legfeljebb egy van nyitva; ha már nyitva van, a menüpont előtérbe hozza (két konfigurációs ablak felülírná egymás módosításait). A konfigurációs ablak a szolgáltatást `IConfigurationEditor`-ként kapja (**terv**, [editor.md](../configuration_engine/editor.md)).

---

## Leállítás

Az alkalmazás csak a tálcamenü Kilépés pontjára áll le (`ShutdownMode="OnExplicitShutdown"`).

- **Mentetlen módosítás:** ha a konfigurációs ablak nyitva van, előbb azt zárjuk be, hogy rákérdezhessen a mentetlen módosításokra. Ha ehhez a felhasználó döntése kell, az alkalmazás ekkor még nem lép ki; a döntés után a Kilépés újra választható (**döntés**). Így módosítás nem vész el észrevétlenül, és a konfigurációs ablak kódjához nem kellett nyúlni.
- **Sorrend** (**döntés**), fordított függőségi sorrendben:
  1. tálcaikon (ne maradjon „szellemikon” a tálcán),
  2. közös léptető (ne fusson több ütem a leálló részeken),
  3. `RenderManager`, majd az overlay host,
  4. OS motor (ne jöjjön több esemény a koordinátorba, amely a Konfigurációs motort kérdezi),
  5. Konfigurációs motor.

---

## Alkalmazott minták ([patterns.md](../patterns.md))

| Kategória | Minta | Alkalmazás helye |
|---|---|---|
| **Szolgáltatáshozzáférés és -konfiguráció** | **Component Configurator** | Az `App` egy helyen példányosítja, köti össze, indítja és állítja le a komponenseket; a futásidejű átkonfigurálás (mentés utáni újratöltés, mintavételezés változása) újraindítás nélkül jut el a komponensekhez. |
| **Szolgáltatáshozzáférés és -konfiguráció** | **Extension Interface** | A host a `ConfigurationService` három interfészét három fogyasztónak adja: `IConfigurationService` a koordinátornak, `IPollingSettingsProvider` az OS motornak, `IConfigurationEditor` a konfigurációs ablaknak. |
| **Szolgáltatáshozzáférés és -konfiguráció** | **Wrapper Facade** | `TrayMenu`: a WinForms `NotifyIcon` mögött; a host csak a három műveletet adja át. |

---

## Ellenőrzés

Az `App` bekötését unit teszt nem fedi le (a valódi Win32 ablakokat és szolgáltatásokat indítja); a `TrayMenu`-nek vannak unit tesztjei (`TrayMenuTests`). Futó alkalmazásban kell kipróbálni: az indítást, a karakter mozgását és megfogását, a kattintás-áteresztést, a tálcamenü pontjait, az overlay-ek megjelenését az OS teszt ablakból, a konfiguráció mentés utáni frissítését és a kilépést.
