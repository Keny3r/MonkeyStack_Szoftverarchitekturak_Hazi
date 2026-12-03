## Animációs motor

A karakter fizikáját és az overlay renderelését megvalósító komponens.

## Megjelenítés

Minden ablak fölött mozgó animált karakter + overlay animáció

## Belső komponensek

### Fizikai motor

A karakter [mozgásállapotát](../../README.md#mozgásállapot-alapállapot) kezelő komponens.

### Overlay motor

A karakter overlay logikája.
- Eseményeket fogad az [OS esemény értesítő motortól](../components.md#os-esemény-értesítő-motor)
- Lekérdezi az overlay állapotot a [Konfigurációs motortól](../components.md#konfigurációs-motor)


## Részletes MVC terv

- [Animáció modell és View](../mvc_architecture.md#animáció)
- [Karakter és Fizika MVC terv](../mvc_architecture.md#karakter-és-fizika)
- [Belső komponens felbontás és architektúra terv](./architecture.md)
- [Fizika és mozgási állapotgép](./physics.md)
- [Overlay ablak és egérbemenet](./overlay_window.md)
- [Alkalmazás host (a komponensek összekötése)](./app_host.md)
- [Akciók és a séta utáni megállás](./actions.md)
- [Unatkozós jelenetek (napozás, függőágy)](./boredom.md)
- [Unatkozós jelenetek kérése az OS Mock View-ból](./boredom_test_buttons.md)
- [Karácsonyi mód (mikulássapka, havazás, hógolyó)](./christmas.md)
- [Ugrás másik ablakra](./jump.md)
