# S1-Anzeige

Windows-Programm für das kleine Display vorne am Mini-PC ACEMAGIC S1 (320 × 170 Pixel).
Es läuft ohne Fenster im Hintergrund und zeigt Uhrzeit sowie Werte von CPU, Arbeitsspeicher, SSD und Netzwerk.
Die mitgelieferte Display-Software des S1 wird damit überflüssig, der Treiber WinRing0 ebenso.

[English description](README.md)

| Kacheln | Tacho | Balken | Verlauf |
|---|---|---|---|
| ![Kacheln](screenshots/muster-kacheln-hoch.png) | ![Tacho](screenshots/muster-tacho-hoch.png) | ![Balken](screenshots/muster-balken-hoch.png) | ![Verlauf](screenshots/muster-verlauf-hoch.png) |

| Großuhr | Analog | Terminal | Nacht |
|---|---|---|---|
| ![Großuhr](screenshots/muster-uhr-hoch.png) | ![Analog](screenshots/muster-analog-hoch.png) | ![Terminal](screenshots/muster-terminal-hoch.png) | ![Nacht](screenshots/muster-nacht-hoch.png) |

| Ringe | Nadel | Säulen | LCD |
|---|---|---|---|
| ![Ringe](screenshots/muster-ringe-hoch.png) | ![Nadel](screenshots/muster-nadel-hoch.png) | ![Säulen](screenshots/muster-saeulen-hoch.png) | ![LCD](screenshots/muster-lcd-hoch.png) |

Jedes Design gibt es auch quer (siehe Ordner `screenshots`).

## Was es kann

- Zwölf Designs: Kacheln, Tacho, Balken, Kurven der letzten 5 Minuten, Großuhr, Analoguhr, grüne Terminal-Schrift, eine gedämpft rote Nachtuhr, drei Ringe ineinander, Zeigerinstrumente, Pegelsäulen und Ziffern im LCD-Stil. Auf Wunsch wechseln sie sich alle paar Minuten ab, auch nur eine Auswahl davon.
- Drehung in 90-Grad-Schritten, je nachdem, wie der S1 steht.
- Symbol unten rechts neben der Windows-Uhr: Ein Klick öffnet ein Schnellmenü für Design, Ausrichtung, Helligkeit und Nachtmodus, ein Doppelklick ein Einstellungsfenster mit Vorschaubildern aller Designs.
- Helligkeit 10 bis 100 % (das Programm zeichnet die Farben dunkler, das Display hat keine eigene Regelung). Der Nachtmodus dimmt im eingestellten Zeitraum oder zeigt die rote Nachtuhr.
- Werte: CPU-Temperatur, Last, Takt und Leistung, Grafik-Last, Arbeitsspeicher, SSD-Temperatur und Belegung, Netzwerk-Tempo der echten Anschlüsse, Laufzeit.
- Hohe Werte werden orange oder rot (zum Beispiel CPU ab 85 °C, RAM oder SSD ab 90 %).
- Änderungen in `s1-anzeige.ini` gelten nach etwa einer Sekunde, ohne Neustart. Im Ordner `Umschalten` liegt für jedes Design und jede Drehung eine Datei zum Doppelklicken.
- Nach dem ersten ganzen Bild schickt das Programm nur die geänderten Stellen. So läuft die Uhr sekundengenau.
- Start beim Hochfahren über die Windows-Aufgabenplanung als SYSTEM. Es kommt keine Rückfrage, und niemand muss angemeldet sein.

## Voraussetzungen

- ACEMAGIC S1 mit Windows 10 oder 11 (getestet auf einem S1 mit Intel N97 und Windows 11).
- Der Treiber [PawnIO](https://pawnio.eu). LibreHardwareMonitor liest damit Temperaturen und Leistung. Fehlt er, bleiben diese Werte leer.
- Die originale ACEMAGIC-Display-Software muss deinstalliert oder abgeschaltet sein. Beide Programme können das Display nicht gleichzeitig nutzen.

## Einrichten

1. `S1-Anzeige.zip` aus den [Releases](https://github.com/MDSign75/s1-anzeige/releases) laden und in einen festen Ordner entpacken, zum Beispiel `C:\Tools\S1-Anzeige`.
2. `einrichten.cmd` doppelklicken und die Frage nach Administratorrechten bestätigen. Die Anzeige startet sofort und künftig bei jedem Hochfahren, das Menü-Symbol bei jeder Anmeldung.
3. Abschalten: `entfernen.cmd` doppelklicken. Die Dateien bleiben im Ordner.

Wer den Download prüfen will: Zu jedem Release gehört die Datei `SHA256SUMS.txt`. In PowerShell muss `Get-FileHash S1-Anzeige.zip` denselben Wert zeigen wie diese Datei. Ein anderer Wert heißt, die Datei wurde verändert oder ist beschädigt.

## Bedienung

Nach dem Einrichten steht unten rechts neben der Windows-Uhr ein Symbol. Bei ausgeblendeten Symbolen steckt es hinter dem kleinen Pfeil.

- **Klick oder Rechtsklick:** Schnellmenü mit Design, Ausrichtung, Helligkeit und Nachtmodus.
- **Doppelklick** (oder „Einstellungen öffnen …“ oben im Schnellmenü): Einstellungsfenster.

Im Fenster gilt jede Änderung sofort, einen Speichern-Knopf gibt es nicht. Die laufende Anzeige übernimmt sie nach etwa einer Sekunde. Die Zeile unten zeigt, ob die Anzeige gerade läuft.

**Seite Design:** Zu jedem Design gibt es ein Vorschaubild. Ein Klick auf das Bild zeigt dieses Design fest an, es bekommt einen blauen Rahmen. Oben stellst du um auf „Designs wechseln“ und wählst die Minuten. Der Haken „Im Wechsel“ unter jedem Bild bestimmt, welche Designs dann drankommen. Ein Haken bleibt immer gesetzt. Steht der S1 quer, zeigt das Fenster die Querfassung der Bilder.

![Einstellungsfenster, Seite Design](screenshots/einstellungen-design.png)

**Seite Anzeige:** Ausrichtung des S1, Helligkeit als Schieberegler, Nachtmodus mit Beginn und Ende der Nacht sowie der Helligkeit nachts.

![Einstellungsfenster, Seite Anzeige](screenshots/einstellungen-anzeige.png)

**Seite Erweitert:** Übertragung (nur geänderte Stellen, Streifenbreite), Abstand der Messungen und Knöpfe, die Einstellungsdatei, Protokoll und Programmordner öffnen.

![Einstellungsfenster, Seite Erweitert](screenshots/einstellungen-erweitert.png)

Alles, was das Fenster einstellt, steht auch in `s1-anzeige.ini` und lässt sich dort von Hand ändern.

## Einstellungen (`s1-anzeige.ini`)

| Eintrag | Werte | Standard |
|---|---|---|
| `design` | `kacheln`, `tacho`, `balken`, `verlauf`, `uhr`, `analog`, `terminal`, `nacht`, `ringe`, `nadel`, `saeulen`, `lcd`, `wechsel` (die Designs aus `wechselliste` im Wechsel) | `kacheln` |
| `wechselminuten` | Minuten je Design bei `design=wechsel` | `5` |
| `wechselliste` | Designs für `design=wechsel`, mit Komma getrennt (z. B. `kacheln,tacho,uhr`), oder `alle`. Schnellmenü und Einstellungsfenster setzen sie per Haken | `alle` |
| `drehung` | `0`, `180` hochkant; `90`, `270` quer | `0` |
| `teilbild` | `an` schickt nur geänderte Stellen, `aus` immer das ganze Bild (langsam, Uhr nur mit Minuten) | `an` |
| `streifen` | Breite der Streifen bei `teilbild=an` in Pixeln, 4 bis 12. 12 baut das Bild am schnellsten auf, 6 hält jedes Paket unter 1024 Pixeln (Standard in 1.1) | `12` |
| `messintervall` | Sekunden zwischen zwei Messungen, 1 bis 60 | `2` |
| `helligkeit` | Helligkeit in Prozent, 10 bis 100 | `100` |
| `nachtmodus` | `aus`, `dimmen` (nachts dunkler), `design` (nachts rote Uhr) | `aus` |
| `nachtvon`, `nachtbis` | Beginn und Ende der Nacht, `22` oder `22:30` | `22`, `7` |
| `nachthelligkeit` | Helligkeit nachts bei `nachtmodus=dimmen` | `30` |

## Warnungen vom Virenschutz

Die Exe-Dateien sind neu und haben keine Code-Signatur. Sie verlangen Administratorrechte, lesen Hardware-Sensoren aus und sprechen ein USB-Gerät an. Manche Virenscanner halten das für verdächtig (Avast meldete beim Entwickeln „IDP.Generic“). Der komplette Quelltext liegt in `src`, das Programm lässt sich selbst bauen. Notfalls für den Programmordner eine Ausnahme einrichten.

## Prüfprogramm

`S1-Pruefung.zip` enthält einen einmaligen Test. Er schreibt alle Sensoren, die LibreHardwareMonitor findet, in `S1-Pruefung-Ergebnis.txt` und zeigt eine Minute lang ein Testbild auf dem Display, 30 Sekunden quer und 30 Sekunden hochkant.

## Selbst bauen

Gebaut wird mit dem C#-Compiler, der in Windows steckt (.NET Framework 4.x). Visual Studio ist nicht nötig.

1. Die Bibliotheken aus `lib/README.md` in den Ordner `lib` legen.
2. `powershell -ExecutionPolicy Bypass -File build.ps1` ausführen.
3. Programme und Release-Zips liegen danach in `dist`.

## So funktioniert das Display

Das Display ist ein USB-HID-Gerät (VID 04D9, PID FD01, Schnittstelle 1) mit einem Bildspeicher von 320 × 170 Pixeln in RGB565. Ein ganzes Bild dauert etwa 2,2 Sekunden. Darum schickt das Programm nach dem ersten Bild nur die geänderten Stellen, in Streifen von 12 × 170 Pixeln (hochkant) oder 160 × 12 Pixeln (quer), die zur Lage des Bildes passen. Ein Paket fasst gut 2000 Pixel. Laut [M-Lietz/acemagic-s1-display](https://github.com/M-Lietz/acemagic-s1-display) quittiert die Firmware fast volle Pakete aber gelegentlich mit Fehlern und läuft mit höchstens 1024 Pixeln stabil. Version 1.1 hat darum 6 Pixel breite Streifen geschickt. Dann baut sich das Bild aber sichtbar Stück für Stück auf, darum ist 1.2 wieder bei 12. Bleiben nach Änderungen Reste des alten Bildes stehen, hilft `streifen=6` (oder 4). Zusätzlich wird jede Sekunde ein weiterer Streifen aufgefrischt, falls das Display ein Paket verpasst hat. Jede Sekunde erwartet das Display ein Lebenszeichen mit der Uhrzeit.

Die Beschreibung der Ansteuerung stammt von [tjaworski/AceMagic-S1-LED-TFT-Linux](https://github.com/tjaworski/AceMagic-S1-LED-TFT-Linux). Dieses Programm ist eine eigene Umsetzung für Windows und enthält keinen Code aus jenem Projekt.

Bekannte Grenze: Die Lüfterdrehzahl des S1 gibt es nicht. LibreHardwareMonitor findet am S1 keinen Lüfter-Sensor. Die originale ACEMAGIC-Software zeigt zwar eine Drehzahl an, aber tjaworski hat das [getestet](https://github.com/tjaworski/AceMagic-S1-LED-TFT-Linux): Bei abgestecktem Lüfter zeigte sie weiter etwa 1000 U/min, unter CPU-Last stieg der Wert sogar. Die Zahl war also nie gemessen. Die S1-Anzeige zeigt an dieser Stelle die SSD-Belegung.

## Lizenz

Der Code in diesem Projekt steht unter der MIT-Lizenz, siehe `LICENSE`. Die mitgelieferten Bibliotheken behalten ihre eigenen Lizenzen, siehe `THIRD-PARTY-NOTICES.md`.

Die S1-Anzeige ist ein inoffizielles Community-Projekt. Es hat keine Verbindung zu ACEMAGIC und wird vom Hersteller weder unterstützt noch empfohlen. ACEMAGIC und zugehörige Namen sind Marken ihrer Inhaber und stehen hier nur, um die unterstützte Hardware zu benennen.

Sicherheitslücken bitte vertraulich melden, siehe `SECURITY.md`. Die Änderungen zwischen den Versionen stehen in `CHANGELOG.md`.
