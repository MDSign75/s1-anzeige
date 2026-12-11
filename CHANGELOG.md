# Changelog / Änderungen

## 1.3.0 (2026-12-11)

- Four new designs, each in portrait and landscape: 9 Ringe (CPU load, CPU temperature and RAM as three nested rings), 10 Nadel (two needle gauges with scale and red zone), 11 Säulen (segment level columns that turn orange and red at the top), 12 LCD (amber seven-segment digits). Twelve designs fill the settings window in full rows.
- New switch files `Design 9` to `Design 12` in the `Umschalten` folder. Existing settings stay as they are; with `wechselliste=alle` the new designs join the rotation.

---

- Vier neue Designs, jeweils hochkant und quer: 9 Ringe (CPU-Last, CPU-Temperatur und RAM als drei Ringe ineinander), 10 Nadel (zwei Zeigerinstrumente mit Skala und rotem Bereich), 11 Säulen (Pegel aus Segmenten, oben orange und rot), 12 LCD (Siebensegment-Ziffern in Bernstein). Mit zwölf Designs ist das Einstellungsfenster in vollen Reihen gefüllt.
- Neue Dateien `Design 9` bis `Design 12` im Ordner `Umschalten`. Vorhandene Einstellungen bleiben, wie sie sind; bei `wechselliste=alle` kommen die neuen Designs mit in den Wechsel.

## 1.2.0 (2026-12-11)

- Choose which designs take part in the rotation: tray menu, Design, "Welche im Wechsel", one checkbox per design. The submenu stays open while ticking, at least one design stays selected. Stored as `wechselliste` in `s1-anzeige.ini` (`alle` = all designs, the behaviour up to 1.1).
- Settings window: double-click the tray icon (or "Einstellungen öffnen" in the menu). Design tab with preview pictures of every design (click = show this design, checkbox = part of the rotation), tabs for rotation, brightness, night mode and transfer settings. A single click still opens the quick menu.
- Default `streifen` back to 12: with 6 the picture builds up visibly strip by strip. If parts of the old picture stay visible, set `streifen=6`. An existing `s1-anzeige.ini` keeps its value.

---

- Auswahl, welche Designs im Wechsel erscheinen: Menü in der Taskleiste, Design, „Welche im Wechsel“, ein Haken je Design. Das Untermenü bleibt beim Anhaken offen, ein Design bleibt mindestens angehakt. Gespeichert als `wechselliste` in `s1-anzeige.ini` (`alle` = alle Designs, wie bis 1.1).
- Einstellungsfenster: Doppelklick auf das Symbol (oder „Einstellungen öffnen“ im Menü). Seite Design mit Vorschaubildern aller Designs (Klick = dieses Design zeigen, Haken = im Wechsel), dazu Seiten für Ausrichtung, Helligkeit, Nachtmodus und Übertragung. Ein einfacher Klick öffnet weiter das Schnellmenü.
- Standard für `streifen` wieder 12: Mit 6 baut sich das Bild sichtbar Streifen für Streifen auf. Bleiben Reste des alten Bildes stehen, `streifen=6` einstellen. Eine vorhandene `s1-anzeige.ini` behält ihren Wert.

## 1.1.0 (2026-12-11)

- Smaller packets for partial updates: strips are now 6 pixels wide, so every packet stays below 1024 pixels. Up to 1.0 they were 12 pixels wide (up to 2040 pixels). New setting `streifen` (4 to 12) in `s1-anzeige.ini`, default 6.
- README: trademark notice, how to verify the download with `SHA256SUMS.txt`, new `SECURITY.md` and this changelog.

---

- Kleinere Pakete beim Teilbild: Die Streifen sind jetzt 6 Pixel breit, jedes Paket bleibt unter 1024 Pixeln. Bis 1.0 waren es 12 Pixel (bis 2040 Pixel). Neue Einstellung `streifen` (4 bis 12) in `s1-anzeige.ini`, Standard 6.
- README: Markenhinweis, Prüfung des Downloads mit `SHA256SUMS.txt`, neue `SECURITY.md` und diese Änderungsliste.

## 1.0.0 (2026-12-10)

First public release. / Erste öffentliche Version.
