# UI-Bericht · Lesbarkeit, Überlappung, Lokalisierung (30.11.2026)

Branch `feature/elevator-platzierung-ui`. „Vorher“ sind die Bilder `nachher_*.jpg` des vorigen Stands (29.11.) und
`vorher_*.jpg`; „Nachher“ sind die neuen Bilder `<ansicht>_<de|en>_<1080p|21x9>.jpg` in diesem Ordner, aufgenommen im
Editor über die echte Game-View mit fester Auflösung (`Editor/UiScreenshotRunner`).

## Befund vorher (bestätigt im Code und in den Bildern)

| Problem | Ursache im Code | Behoben durch |
| --- | --- | --- |
| „F10“ ragt aus der Hilfebox, Auftragskarte quetscht Credits und „Voll beladen = Abflug“ in eine Zeile | feste Pixelboxen, `TextWrappingModes.NoWrap`, überlappende Label-Rechtecke | Textrollen mit Umbruch/Auto-Size, `AutoBox` (Box wächst mit dem Text), Auftragskarte mit eigenen Zeilen |
| Bank: Statusmeldung „Willkommen auf der Raumstation“ über „9 Buy · 260“, „Zurück“ überlappt Kartenreihe | Status-Label im Kartenbereich; 900×600-Panel bei UI-Skalierung > 100 % größer als der Bildschirm | Meldungen nur noch im Toast-Bereich; Fußzeile als eigene Zeile unter dem Raster; `FitToScreen` |
| Einstellungen: Akzentbalken breiter als die Karte | gleiche Ursache (Panel größer als verfügbarer Platz) | `FitToScreen` für alle großen Panels |
| Kleine helle Texte über hellem Himmel | `Muted` (196,202,232) auf transparentem Navy, keine Kontur | `Muted` → (218,224,248), Kontur für Text direkt über der Welt (Kompass, Marke, Balkenwerte) |
| Schriftgrößen 11–13 px bei 720p-Referenz | individuelle Größen je Label | Mindestgrößen je Rolle: Fließtext 12 (≙ 18 px bei 1080p), Hinweise 11 (≙ 16,5 px) |
| `Cu/Fe/Qz/Xc` ohne Erklärung | Kürzel in den Erz-Chips | ausgeschriebene, lokalisierte Namen |
| Sprachmix (Englisch eingestellt, viele Texte Deutsch), kaputte Zeichen „�“ im Titel | hart codierte Strings in HUD, Bank, Menüs, Meldungen; falsch kodierte „·“ | alle sichtbaren Texte über `Localization` (Schlüssel + Datenübersetzung), Welt-Schilder am Lift werden bei Sprachwechsel neu beschriftet |
| Ellipsis-Zeichen fehlt im Fredoka-Atlas | – (neu entdeckt) | Überlauf-Modus „Truncate“, „…“ in Texten durch „...“ ersetzt; Test verbietet „…“ |

## Kontrast (WCAG AA, Fließtext ≥ 4,5 : 1)

Ungünstigster Fall: halbtransparentes Panel über weißem Himmel. Berechnet nach WCAG 2.1 (relative Luminanz).
Der EditMode-Test `UiTextTests.TextColoursReachWcagAaOnTheirPanels` prüft dieselben Paare.

| Paar | Kontrast |
| --- | --- |
| Text (Paper) auf Navy | 10,1 : 1 |
| Nebentext (Muted, neu) auf Navy | 8,0 : 1 |
| Nebentext (Muted, alt) auf Navy | 6,5 : 1 |
| Mint auf Navy | 7,3 : 1 |
| Text auf Ink | 12,1 : 1 |
| Nebentext auf Ink | 9,6 : 1 |
| Buttontext auf Slate | 7,3 : 1 |
| Dunkel auf Gelb (Tipp, Erfolgs-Toast) | 10,8 : 1 |

## Automatische Prüfung

`UiLayoutPlayTests` öffnet HUD (mit langer Statusmeldung), Pause, Einstellungen, Inventar/Crew (inkl. Koop-Beitritt),
Upgrade-Bank (alle drei Reiter), Titel und Endbildschirm in DE und EN bei 1280×720, 1920×1080, 2560×1440, 3440×1440 und
1920×1200 mit 75/100/150 % UI-Skalierung (270 Zustände) und prüft: kein `TMP_Text` läuft über oder wird abgeschnitten,
keine Geschwister mit Text (Buttons, Labels, Karten, Panels, HUD-Gruppen) überlappen, nichts verlässt den Bildschirm.
Zusätzlich passt jeder Aktionshinweis (`hint.*`, `teleport.*`, `vehicle.*`, `build.hint`) in beiden Sprachen in die
Hinweisbox. `UiTextTests` prüft: jeder Schlüssel hat DE und EN mit gleichen Platzhaltern und Tasten-Chips, alle
Datentexte (Materialien, Aufträge, Werkzeuge, Upgrades, Fahrzeuge) haben eine englische Übersetzung, und in `UI/` gibt es
keine hart codierten sichtbaren Texte (Scan auf Zuweisungen an `.text`, `Notify`, `Show`, `Set`).

## Nicht geprüft

Echte Monitore in 1440p/21:9 (nur Game-View mit fester Auflösung und emulierte Canvas-Größen), Gamepad-Fokusreihenfolge
in den neu angeordneten Menüs, Safe Area auf Geräten mit Notch (Code vorhanden, unter Windows ist die Safe Area der
ganze Bildschirm).
