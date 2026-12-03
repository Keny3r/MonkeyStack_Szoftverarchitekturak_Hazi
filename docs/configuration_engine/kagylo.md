## Kagyló, a tengeri vidra

A második szállított [karakter](../../README.md#screenmate-karakter), Mangó mellett. Minden képe az [`assets/characters/kagylo`](../../assets/characters/kagylo) alatt van. A források a migrációval bekerülnek az adatbázisba ([actions_schema.md](./actions_schema.md#szállított-akciók-migráció)), így a konfigurációs ablakban tallózás nélkül kiválaszthatók. Mangó marad az alapkarakter. A közös formai szabályok: [default_overlays.md](./default_overlays.md#alapkarakter-mangó).

Minden kép 100×100 px-es, átlátszó PNG, jobbra néző karakterrel, a talppont a kép alján.

---

### Változatok

| Mappa | Leírás |
|---|---|
| `v1/{idle,walking,falling,dragging}` | Első változat: Mangó stílusában, vastag körvonallal, két lábon álló figura |
| `v2/{idle,walking,falling,dragging}` | **Javasolt:** oldalnézet, négy lábon jár, Idle-ben két lábra áll és a kagylót kopogtatja, a feje folyamatosan megy át a testébe; húzáskor macskaként lóg, és a kagylóba kapaszkodik |
| `overlays/{goz,kagylokupac,hinarpokroc,buborekok,tengericsillag}` | Vidrás [overlay-ek](./default_overlays.md#overlay-ek-és-régiók) a meglévő régiókhoz |
| `v2/actions/…` | A két [akció](../character_engine/actions.md) fázisai (lásd lent) |

### Overlay-ek

| Mappa | Régió | Mangó-megfelelő |
|---|---|---|
| `overlays/goz` (8) | `fejtető` | Kis tűz |
| `overlays/kagylokupac` (12) | `oldalak` | Banánhéjak |
| `overlays/hinarpokroc` (12) | `fejtető` | Hálósapka (a v1 fejéhez igazítva) |
| `overlays/buborekok` (12) | `jobb felső` | Álmosság |
| `overlays/tengericsillag` (12) | `jobb felső` | Unatkozás |

### Akciók képei (`v2/actions`)

| Mappa | Fázis | Képkocka | Mit mutat |
|---|---|---|---|
| `elejt` | `Drop` | 12 | Kopogtatás közben kicsúszik a kagyló, leesik a lába elé; ő nem veszi észre |
| `kagylo_foldon` | `Prop` | 12 | A földön fekvő kagyló, néha megcsillan |
| `ures_idle`, `ures_walking`, `ures_falling`, `ures_dragging` | `Empty*` | 16, 8, 6, 12 | A mozgásállapotok kagyló nélkül (a v2 sétája és esése amúgy sem mutatja a kagylót) |
| `megremul` | `Startle` | 10 | Megtapogatja a hasát, felugrik, mancsok az arcon, „!” |
| `rohan` | `Run` | 8 | Négy lábon rohan, hátracsapott fülek, sebességvonalak |
| `szomoru` | `Sad` | 12 | Lógó fej és fülek, könnycsepp |
| `felvesz` | `PickUp` | 20 | Leguggol, felveszi, a feje fölé emeli, ragyogás és csillagok, majd magához öleli |
| `medence_elo` | `Start` | 30 | Félrelép, a hasán lévő zsebből elővesz egy apró medencét, feldobja; a levegőben megnő, és mellette landol. Átmászik a peremén, beleül, hanyatt fekszik |
| `medence_uszik` | `Loop` | 24 | Hanyatt úszik, a hasán kopogtatja a kagylót, közben egy nagyot ugrik (teljes méretben) és visszaveti magát |
| `medence_el` | `End` | 30 | Ugyanez visszafelé: feláll, kimászik, a medence összezsugorodik, visszaugrik a mancsába, zsebre teszi, visszalép középre |

### Unatkozás képei (`v2/actions`)

A két unatkozós jelenet ([boredom.md](../character_engine/boredom.md)):

| Mappa | Akció, fázis | Képkocka | Mit mutat |
|---|---|---|---|
| `napozas_elo` | Napozás, `Start` | 36 | Mint a `medence_elo` (zsebből, feldobja, belemászik), majd felteszi a napszemüveget |
| `napozas` | Napozás, `Loop` | 24 | Napszemüvegben hanyatt fekszik, egyik mancsa a feje mögött, a kagyló az ölében; néha megcsillan a szemüveg |
| `napozas_el` | Napozás, `End` | 34 | Felteszi a szemüveget a homlokára, majd mint a `medence_el` (kimászik, zsebre teszi) |
| `fuggoagy_elo` | Függőágy, `Start` | 18 | A fák tövénél porfelhő, kifeszül a függőágy, beleugrik (végig ugyanakkora marad), kileng |
| `fuggoagy` | Függőágy, `Loop` | 24 | Alszik a hintázó függőágyban, a kagyló a hasán, „z”-k szállnak |
| `fuggoagy_el` | Függőágy, `End` | 14 | Felébred, kiugrik, a függőágy összetekeredik, porfelhő a fák tövénél |
| `palma_bal`, `palma_jobb` | Függőágy, `LeftProp`, `RightProp` | 12, 12 | A két pálmafa (külön kellék), a lomb lengedezik; a törzs a kép alján középen |

### Ugrás képei (`v2/actions`)

| Mappa | Fázis | Képkocka | Mit mutat ([jump.md](../character_engine/jump.md)) |
|---|---|---|---|
| `ugras_elo` | `Start` | 6 | Két lábról négy lábra ereszkedik, rugóként összenyomódik |
| `ugras` | `Loop` | 6 | Repül: megnyúlt test, felfelé néző orr |
| `ugras_le` | `End` | 6 | Landol, összenyomódik, majd két lábra áll |

---

### Kagylóra váltás

1. **Karakter fül:** a négy mozgásállapothoz válaszd a `Kagyló v2 – Idle / Walking / Falling / Dragging` forrást.
2. **Szabályok fül (opcionális):** a meglévő szabályok forrását cseréld a vidrás overlay-ekre (`Kagyló – Gőz` stb.). A régió (kizáró csoport) maradjon ugyanaz.
3. **Mentés:** a változás újraindítás nélkül érvényesül.

### Akciók bekapcsolása

A konfigurációs ablak „Akciók” fülén ([actions_view.md](./actions_view.md)) kapcsolhatók be, és ott állítható a gyakoriságuk is. Fül nélkül az adatbázisban is bekapcsolhatók: `%LOCALAPPDATA%\MonkeyStack\config.db`, `CharacterAction` tábla, `IsEnabled = 1`. Például a DB Browser for SQLite programmal, vagy Pythonnal:

```powershell
python -c "import sqlite3,os; db=sqlite3.connect(os.path.expandvars(r'%LOCALAPPDATA%\MonkeyStack\config.db')); db.execute('UPDATE CharacterAction SET IsEnabled=1'); db.commit()"
```

Az esély és az időtartamok ugyanott állíthatók (`ChancePercent`, `CooldownSeconds`, `MinDurationSeconds`, `MaxDurationSeconds`). A változás a következő indításkor vagy a következő mentés utáni újratöltéskor érvényesül.

---

### Ismert korlátok

- A v2 a séta közben négy lábon jár, így a feje lejjebb és jobbra kerül. A `fejtető` régió overlay-ei ilyenkor elcsúsznak, Idle-ben a helyükön vannak.
- A `hinarpokroc` overlay a v1 fejéhez készült, a v2-n kicsit pontatlanul ül.
- A képeket Python-szkript rajzolta (PIL, egyszerű formákból). A szkript nincs a repóban.
