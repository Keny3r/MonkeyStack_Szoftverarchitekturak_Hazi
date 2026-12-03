# Futtatás egyetlen exe-ből

Az alkalmazás (a [Screenmate](../README.md#screenmate-karakter), az OS Mock View és a konfigurációs ablak egy közös
memóriatérben, lásd [app_host.md](character_engine/app_host.md)) egyetlen, telepítés nélkül futtatható exe-be
csomagolható. A .NET futtatókörnyezet, a natív könyvtárak (SQLite, WPF) és a szállított képek (`assets`) is benne vannak,
így a célgépre semmit nem kell telepíteni.

## Elkészítés

A repó gyökeréből:

```powershell
dotnet publish src/CharacterEngine -p:PublishProfile=SingleExe
```

Az eredmény: `publish\ScreenMate.exe` (kb. 80 MB, a `publish` mappa nincs verziókezelve). A beállítások a
[SingleExe.pubxml](../src/CharacterEngine/Properties/PublishProfiles/SingleExe.pubxml) profilban vannak: `win-x64`,
önálló (self-contained), egyfájlos, a tartalomfájlok és a natív könyvtárak is az exe-be kerülnek.

Az exe bárhová másolható. Induláskor a beágyazott fájlok a `%TEMP%\.net\ScreenMate\` mappába csomagolódnak ki,
ezért a relatív forrásútvonalak ([Animációs forrás](../README.md#animációs-forrás)) ugyanúgy működnek, mint fejlesztés
közben.

## Indítás

Dupla kattintás az exe-n. Az alkalmazás a tálcán, a rejtett ikonok között jelenik meg: innen nyitható a konfigurációs
ablak (*Beállítások*), az OS Mock View (*OS teszt*) és itt lehet kilépni.

## Adatbázis

Ezen az ágon az alkalmazás saját konfigurációs adatbázist használ: `%LOCALAPPDATA%\MonkeyStack\Kagylo\config.db`. A main
ág alapértelmezett adatbázisa (`%LOCALAPPDATA%\MonkeyStack\config.db`) így érintetlen marad, mert a Kagyló akciói és
forrásai olyan táblákat és sorokat adnak hozzá, amelyeket a main ág nem ismer (lásd
[actions_schema.md](configuration_engine/actions_schema.md)). Ha a fájl nem létezik, az első indításkor az
alapértelmezett adatokkal jön létre.

## Ikon és parancsikon

Az exe neve `ScreenMate.exe`, az ikonja a kis vidra
([ScreenMate.ico](../src/CharacterEngine/ScreenMate.ico), 16–256 px; a kis méreteken csak a feje látszik, hogy felismerhető
maradjon). Az ikon az exe-be van fordítva, ezért az asztalra küldött parancsikonon (jobb klikk → *Küldés* → *Asztal
(parancsikon létrehozása)*) és a tálcán is ez látszik. A tálcaikon a vidra egy képkockája.
