## Konfigurációs ablak – „Akciók” fül

A konfigurációs ablak ötödik füle ([view.md](./view.md) bővítése): itt kapcsolhatók be a karakter [akciói](../character_engine/actions.md), és itt állítható a gyakoriságuk. A tárolás és a validálás: [actions_schema.md](./actions_schema.md). Fogalmak: [Szótár](../../README.md#szótár).

---

### Felépítés

Akciónként egy fix sor. Akciót hozzáadni vagy törölni nem lehet, és a fázisok animációi sem itt választhatók ki.

| Oszlop | Mező | Érvényes érték |
|---|---|---|
| Akció | név, és hogy mikor indul | – |
| Bekapcsolva | `IsEnabled` | a kikapcsolt akció megmarad, csak nem indul |
| Gyakoriság | véletlen akciónál `ChancePercent` (% esély minden kiváltó pillanatban); unatkozós akciónál `InactivityMinutes` (ennyi perc inaktivitás után) és `ChancePercent` mint súly | 0–100; 1–1440 perc |
| Szünet utána | `CooldownSeconds` | 0–3600 s |
| Időtartam | `MinDurationSeconds`–`MaxDurationSeconds` (kagyló nélkül / úszás / napozás / hintázás; az ugrásnál nincs szerepe) | 1–600 s, a legrövidebb ≤ a leghosszabb |

- A hibák a többi fülhöz hasonlóan a mező alatt és a fül fejlécében jelennek meg („Akciók (1)”). Az „N hiba” felirat ide is navigál ([view.md, „Mezőnkénti hibajelzés”](./view.md)).
- Az **Alapértékek visszaállítása** gomb a szállított akciók gyakoriságát és időtartamait állítja vissza ([`KagyloDefaults`](../../src/ConfigurationEngine/Model/KagyloDefaults.cs)), a bekapcsolást nem.
- A változás **Mentés** után újraindítás nélkül érvényesül (`ConfigurationChanged`).

Fájlok:
- [`View/Tabs/ActionsTabViewModel.cs`](../../src/ConfigurationEngine/View/Tabs/ActionsTabViewModel.cs)
- [`ActionRowViewModel.cs`](../../src/ConfigurationEngine/View/Tabs/ActionRowViewModel.cs)
- [`ActionsTabView.xaml`](../../src/ConfigurationEngine/View/Tabs/ActionsTabView.xaml)
- Tesztek: [`ActionsTabTests`](../../tests/ConfigurationEngine.Tests/View/ActionsTabTests.cs)

### Alkalmazott minták ([patterns.md](../patterns.md))

- **MVVM a meglévő építőelemekkel:** a sor egy `EditableItemViewModel` `InputField`-ekkel, ugyanúgy, mint a „Mintavételezés” fül. A hibák a `Kind` + `ItemKey` + `PropertyName` hármas szerint kerülnek a mezőkhöz.
- **Component Configurator:** a fül csak a szerkesztett másolatot módosítja, a futó konfiguráció mentéskor cserélődik.

### Továbbfejlesztés

- A fázisok animációinak kiválasztása és előnézete soronként.
- Saját akció hozzáadása (fajta választásával).
