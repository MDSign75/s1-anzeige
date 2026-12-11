# S1-Anzeige

Windows program for the small front display of the ACEMAGIC S1 mini PC (320 × 170 pixels).
It runs in the background without a window and shows clock, CPU, memory, SSD and network values.
It replaces the display software that comes with the S1 and does not need the WinRing0 driver.

[Deutsche Beschreibung](README.de.md)

| Tiles | Gauges | Bars | History |
|---|---|---|---|
| ![Tiles](screenshots/muster-kacheln-hoch.png) | ![Gauges](screenshots/muster-tacho-hoch.png) | ![Bars](screenshots/muster-balken-hoch.png) | ![History](screenshots/muster-verlauf-hoch.png) |

| Big clock | Analog | Terminal | Night |
|---|---|---|---|
| ![Big clock](screenshots/muster-uhr-hoch.png) | ![Analog](screenshots/muster-analog-hoch.png) | ![Terminal](screenshots/muster-terminal-hoch.png) | ![Night](screenshots/muster-nacht-hoch.png) |

| Rings | Needle | Columns | LCD |
|---|---|---|---|
| ![Rings](screenshots/muster-ringe-hoch.png) | ![Needle](screenshots/muster-nadel-hoch.png) | ![Columns](screenshots/muster-saeulen-hoch.png) | ![LCD](screenshots/muster-lcd-hoch.png) |

Every design also has a landscape layout (see the `screenshots` folder).

## Features

- Twelve designs: tiles, gauges, bars, history graphs of the last 5 minutes, big clock, analog clock, green terminal text, dim red night clock, three nested rings, needle gauges, segment columns and LCD-style digits. Optional automatic change every few minutes, through all designs or a selection.
- Rotation in 90 degree steps for every way the S1 can stand.
- Tray icon next to the Windows clock: a click opens a quick menu for design, rotation, brightness and night mode, a double click opens a settings window with preview pictures of all designs.
- Brightness 10 to 100 % (the program draws darker colors, the display has no brightness control of its own). Night mode dims the screen or switches to the red night clock during set hours.
- Values: CPU temperature, load, clock and package power, GPU load, RAM, SSD temperature and used space, network speed of the physical adapters, uptime.
- Values turn orange or red when they get high (for example CPU from 85 °C, RAM or SSD from 90 %).
- Changes in `s1-anzeige.ini` apply within about one second, no restart needed. The `Umschalten` folder has one double-click file per design and rotation.
- Fast updates: after the first full frame only changed screen blocks are sent, so the clock updates every second.
- Starts at boot through Windows Task Scheduler as SYSTEM, so no UAC prompt and no logged-in user are needed.

## Requirements

- ACEMAGIC S1 with Windows 10 or 11 (tested on an S1 with Intel N97 and Windows 11).
- The [PawnIO](https://pawnio.eu) driver. LibreHardwareMonitor uses it to read temperatures and power. Without it, those values stay empty.
- Uninstall or disable the original ACEMAGIC display software. Both programs cannot use the display at the same time.

## Install

1. Download `S1-Anzeige.zip` from the [releases](https://github.com/MDSign75/s1-anzeige/releases) and unpack it to a permanent folder, for example `C:\Tools\S1-Anzeige`.
2. Double-click `einrichten.cmd` and confirm the administrator prompt. The display starts right away and on every boot. The tray menu starts at every logon.
3. To remove: double-click `entfernen.cmd`. The files stay in the folder.

Optional check of the download: every release has a file `SHA256SUMS.txt`. In PowerShell, `Get-FileHash S1-Anzeige.zip` must show the same value as that file. A different value means the file was changed or damaged.

The file names and messages are in German. `ANLEITUNG.txt` explains everything in German.

## Usage

After installing, an icon sits next to the Windows clock. If tray icons are hidden, it is behind the small arrow.

- **Click or right-click:** quick menu with design, rotation, brightness and night mode.
- **Double-click** (or "Einstellungen öffnen …" at the top of the quick menu): settings window.

In the window every change applies at once, there is no save button. The running display picks it up after about a second. The line at the bottom shows whether the display is running.

**Design tab:** every design has a preview picture. Clicking a picture shows that design permanently and marks it with a blue frame. Switch to "Designs wechseln" at the top to rotate and set the minutes. The checkbox "Im Wechsel" under each picture decides which designs take part in the rotation. At least one stays ticked. When the S1 stands sideways, the window shows the landscape pictures.

![Settings window, design tab](screenshots/einstellungen-design.png)

**Anzeige tab:** rotation of the S1, brightness slider, night mode with start and end of the night and the night brightness.

![Settings window, display tab](screenshots/einstellungen-anzeige.png)

**Erweitert tab:** transfer settings (changed parts only, strip width), measuring interval, and buttons that open the settings file, the log and the program folder.

![Settings window, advanced tab](screenshots/einstellungen-erweitert.png)

Everything the window sets is stored in `s1-anzeige.ini` and can be edited there by hand as well. The window is in German.

## Settings (`s1-anzeige.ini`)

| Key | Values | Default |
|---|---|---|
| `design` | `kacheln` (tiles), `tacho` (gauges), `balken` (bars), `verlauf` (history), `uhr` (big clock), `analog`, `terminal`, `nacht` (night), `ringe` (rings), `nadel` (needle gauges), `saeulen` (columns), `lcd`, `wechsel` (rotate through the designs in `wechselliste`) | `kacheln` |
| `wechselminuten` | minutes per design when `design=wechsel` | `5` |
| `wechselliste` | designs used by `design=wechsel`, comma separated (e.g. `kacheln,tacho,uhr`), or `alle`. The quick menu and the settings window set it with checkboxes | `alle` |
| `drehung` | `0`, `180` portrait; `90`, `270` landscape | `0` |
| `teilbild` | `an` sends only changed blocks, `aus` always sends the full frame (slow, clock shows minutes only) | `an` |
| `streifen` | strip width in pixels for `teilbild=an`, 4 to 12. 12 builds the picture fastest, 6 keeps every packet below 1024 pixels (default in 1.1) | `12` |
| `messintervall` | seconds between sensor readings, 1 to 60 | `2` |
| `helligkeit` | brightness in percent, 10 to 100 | `100` |
| `nachtmodus` | `aus` (off), `dimmen` (dim at night), `design` (night clock at night) | `aus` |
| `nachtvon`, `nachtbis` | night start and end, `22` or `22:30` | `22`, `7` |
| `nachthelligkeit` | brightness at night when `nachtmodus=dimmen` | `30` |

## Antivirus warnings

The exe files are new and not code-signed. They request administrator rights, read hardware sensors and talk to a USB device. Some antivirus programs flag this as suspicious (Avast reported "IDP.Generic" during development). The full source is in `src`, and you can build it yourself. If needed, add an exception for the program folder.

## Test tool

`S1-Pruefung.zip` contains a one-time test. It lists all sensors LibreHardwareMonitor finds into `S1-Pruefung-Ergebnis.txt` and shows a test image on the display for one minute, 30 seconds in landscape and 30 seconds in portrait.

## Build

The build uses the C# compiler that ships with Windows (.NET Framework 4.x). No Visual Studio needed.

1. Put the libraries listed in `lib/README.md` into `lib`.
2. Run `powershell -ExecutionPolicy Bypass -File build.ps1`.
3. The programs and release zips are in `dist`.

## How the display works

The display is a USB HID device (VID 04D9, PID FD01, interface 1) with a 320 × 170 RGB565 frame buffer. A full frame takes about 2.2 seconds, so after the first frame the program sends only the changed parts, in strips of 12 × 170 pixels (portrait) or 160 × 12 pixels (landscape) that follow the screen orientation. A packet holds about 2000 pixels. According to [M-Lietz/acemagic-s1-display](https://github.com/M-Lietz/acemagic-s1-display) the firmware sometimes rejects nearly full packets and works reliably with at most 1024 pixels. Version 1.1 therefore used 6 pixel strips, but the screen then builds up visibly piece by piece, so 1.2 is back to 12. If parts of the old image stay visible after a change, set `streifen=6` (or 4). One more strip is refreshed every second in case the display missed a packet. The display expects a heartbeat with the current time every second.

The protocol description comes from [tjaworski/AceMagic-S1-LED-TFT-Linux](https://github.com/tjaworski/AceMagic-S1-LED-TFT-Linux). This program is a separate implementation for Windows and contains no code from that project.

Known limit: the fan speed of the S1 is not available. LibreHardwareMonitor finds no fan sensor on the S1. The original ACEMAGIC software shows a fan speed, but tjaworski [tested it](https://github.com/tjaworski/AceMagic-S1-LED-TFT-Linux): with the fan unplugged it still showed about 1000 RPM, and the value rose under CPU load. So that number was never measured, and S1-Anzeige shows the SSD usage in its place.

## License

The code in this repository is under the MIT license, see `LICENSE`. The bundled libraries keep their own licenses, see `THIRD-PARTY-NOTICES.md`.

S1-Anzeige is an unofficial community project. It is not affiliated with, endorsed or supported by ACEMAGIC. ACEMAGIC and related names are trademarks of their respective owners and are used here only to name the supported hardware.

Security issues: please report them privately, see `SECURITY.md`. Changes between versions are listed in `CHANGELOG.md`.
