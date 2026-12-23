# MMX 200 Companion (inoffiziell)

**Inoffizielle Software. Nicht von beyerdynamic.**

Ein kleines Programm für den Windows-Infobereich (neben der Uhr) zum Funk-Headset
beyerdynamic MMX 200 wireless.

## Was die App heute kann

- **Lautstärke und Stumm** für Ausgabe und Mikrofon. Sie regelt nur die beiden Audiogeräte
  des Dongles, nicht das Windows-Standardgerät, falls das ein anderes ist.
- **Equalizer**, getrennt für Ausgabe und Mikrofon, mit Profilen. Dafür braucht es das
  kostenlose Programm Equalizer APO.
- **Mithören:** die eigene Stimme im Kopfhörer.
- **Status am Symbol:** ob der Dongle da ist und, nach einer Prüfung durch dich, ob das
  Headset verbunden ist.
- **Lautstärke-Schutz** für die Ausgabe (anfangs aus).
- **Diagnose:** schreibt mit, was der Dongle meldet.
- **Mit Windows starten** (anfangs an).

Die Oberfläche ist deutsch, wenn Windows deutsch ist, sonst englisch.

## Was die App noch nicht kann, und warum

- **Akkustand anzeigen** und **Modi umschalten** (z. B. Augmented Mode): Dafür muss man das
  Protokoll des Dongles kennen, und das ist nicht dokumentiert. Das ist Stufe 2. Ob es
  klappt, ist offen.
- **Die App schickt dem Dongle keine Befehle.** Auf den Herstellerkanälen liest sie nur mit,
  denn ein geratener Befehl könnte den Dongle unbrauchbar machen. (Lautstärke, Stumm und
  Mithören laufen wie bei jedem Programm über Windows.)
- Auch nicht dabei: Game/Chat-Mix, Firmware-Updates, Kabelbetrieb, andere Headsets, Linux
  und macOS.

**Firmware-Updates** machst du weiter mit dem offiziellen Update Hub von beyerdynamic.
**Beende die App vorher** (Rechtsklick auf das Symbol, „Beenden“): Sie hält den Dongle zum
Mitlesen offen, und ob sich beide vertragen, ist nicht geprüft.

### Noch nicht geprüft

- **Equalizer APO:** Das Zusammenspiel wurde nur anhand des veröffentlichten Quelltexts von
  Equalizer APO getestet, noch nie mit einer echten Installation auf diesem Rechner.
- **Equalizer und Mithören** hat noch niemand mit den Ohren geprüft.
- Das **Symbol** im Infobereich hat sich noch niemand angesehen.
- Ob das **Lautstärkerad** (oder die Stummtaste) am Headset die Windows-Lautstärke
  verstellt, ist unbekannt. Regelt das Headset nur intern, sieht die App nichts davon.
- **„verbunden“ und „getrennt“** sind erst verlässlich, wenn der Statusbericht an deinem
  Headset bestätigt ist (siehe [Diagnose](#diagnose-mitschnitt-für-stufe-2)).
- Der **Autostart** bei der Anmeldung nach einem Kaltstart und das **Abziehen des Dongles**
  im laufenden Betrieb wurden noch nicht ausprobiert.
- Auch nicht ausprobiert: wie sich die App nach einem Neustart des Dienstes
  **Windows-Audio** und nach dem Aufwachen aus dem **Standby** verhält.

## Voraussetzungen

- Windows 11
- Der Funkdongle des Headsets („beyerdynamic LL Adapter“, USB 2E50:002F)
- Nur für den Equalizer: Equalizer APO

Die App braucht keine Administratorrechte und kein installiertes .NET.

## Starten

Die App ist eine einzelne Datei: `dist\Mmx200Companion.exe` (entsteht mit `build.ps1`, siehe
[Für Entwickler](#für-entwickler)).

**Vor dem ersten Start** am besten an einen festen Platz kopieren, z. B. nach
`%LOCALAPPDATA%\Programs\Mmx200Companion\`, denn der Autostart merkt sich den Ort.

Nach dem Doppelklick öffnet sich **kein Fenster**. Die App zeigt nur ein Kopfhörer-Symbol im
Infobereich. Windows 11 versteckt neue Symbole oft hinter dem Pfeil **^**; von dort kannst
du es auf die Taskleiste ziehen. Läuft die App schon, passiert beim zweiten Start nichts.
Kann sie nicht starten, erscheint keine Meldung; der Grund steht im Protokoll (siehe
[Speicherorte](#speicherorte)).

### Das Symbol

| Aussehen | Bedeutung (steht auch im Tooltip) |
|---|---|
| Kopfhörer in der Akzentfarbe von Windows | verbunden |
| grauer Kopfhörer, durchgestrichen | getrennt |
| grauer Kopfhörer ohne Zeichen | Status unbekannt |
| grauer Kopfhörer mit gelbem Warndreieck | Dongle fehlt |

**Anfangs ist „Status unbekannt“ normal.** Solange die Einstellung „Anzeigen, ob das Headset
verbunden ist“ aus ist, gibt es nur „Status unbekannt“ und „Dongle fehlt“.

### Klicks auf das Symbol

**Linksklick** öffnet ein kleines Fenster. Esc oder ein Klick daneben schließt es.

- **Ausgabe** und **Mikrofon:** Lautstärkeregler und Stumm-Knopf
- **Mithören:** Regler und Schalter
- **EQ Ausgabe** und **EQ Mikrofon:** Profil und Schalter. Solange Equalizer APO nicht
  eingerichtet ist, steht dort stattdessen ein Hinweis oder die Anleitung.
- **Equalizer…**, **Diagnose…**, **Einstellungen…** öffnen die drei Fenster.

**Rechtsklick** zeigt ein Menü: „Stumm“ (Ausgabe), „EQ Ausgabe“, „EQ Mikrofon“,
„Einstellungen…“, „Beenden“.

### Fenster „Equalizer“

Zwei Reiter, „Ausgabe“ und „Mikrofon“, je mit Schalter, „Profil“, „Vorverstärkung“ und
10 Bändern (31 Hz bis 16 kHz, ±12 dB). Änderungen wirken sofort.

- Mitgeliefert sind „Neutral“, „Bass“ und „Shooter“ (Ausgabe) sowie „Neutral“ und „Stimme
  klar“ (Mikrofon). Eigene Profile legst du mit „Speichern unter…“ an.
- „Speichern“, „Umbenennen…“ und „Löschen“ gehen nur bei eigenen Profilen. „Löschen“ fragt
  nicht nach. „Zurücksetzen“ verwirft nicht gespeicherte Änderungen.
- Nicht gespeicherte Änderungen gelten nur, bis du ein anderes Profil wählst oder die App
  neu startest.
- Hebst du Bänder stark an, senke die Vorverstärkung, sonst kann es verzerren.

### Fenster „Einstellungen“

- **Mit Windows starten**
- **Lautstärke-Schutz** mit **Höchste Lautstärke:** senkt die Ausgabe nach dem Verbinden auf
  höchstens diesen Wert. Ohne die Statusanzeige heißt „nach dem Verbinden“: beim Start der
  App und beim Einstecken des Dongles.
- **Anzeigen, ob das Headset verbunden ist:** erst nach der Prüfung mit der Diagnose
  einschalten.
- **Info:** Version und die Ordner der App („Ordner öffnen“).

## Equalizer APO einrichten

Equalizer APO ist ein fremdes, kostenloses Programm. Es rechnet den Equalizer, die App sagt
ihm nur, was es tun soll.

**Vorher wissen:**

- Die Installation braucht **Administratorrechte**.
- Laut seinem Quelltext **schaltet der Installer den geschützten Audiomodus von Windows
  systemweit ab** (Registry-Wert `DisableProtectedAudioDG=1`). Das betrifft alle
  Audiogeräte, nicht nur das Headset. Beim Deinstallieren wird der Wert laut Quelltext
  wieder entfernt.
- Der Equalizer **wirkt auch, wenn die App beendet ist.** Abschalten kannst du ihn in der App,
  solange der Dongle eingesteckt ist.

**Schritte:**

1. Equalizer APO von der Projektseite laden: <https://sourceforge.net/projects/equalizerapo/>
2. Installieren und dabei die Administratorrechte bestätigen.
3. Am Ende öffnet sich der **Configurator** (neuere Versionen: **Device Selector**). Dort
   **„beyerdynamic LL Adapter“ zweimal** ankreuzen: bei der Wiedergabe („Playback devices“)
   **und** bei der Aufnahme („Capture devices“).
4. Windows neu starten, falls du dazu aufgefordert wirst.
5. **Die Lautstärke senken, bevor du die App wieder startest** oder, falls sie noch läuft, ihr
   kleines Fenster öffnest. Beim ersten Einrichten schaltet sie die Beispielzeilen von
   Equalizer APO ab, darunter eine Absenkung um 6 dB. Danach ist **jedes** Gerät lauter, das
   in Equalizer APO angekreuzt ist, nicht nur das Headset.
6. Zeigt die App noch die Anleitung, dort auf **„Erneut prüfen“** klicken. Dann den EQ
   einschalten; er ist anfangs aus.

**Kein Unterschied zu hören?** Equalizer APO braucht die Audioverbesserungen von Windows.
Sieh in den Soundeinstellungen von Windows beim Headset nach, ob sie eingeschaltet sind, und
zwar bei der Ausgabe und beim Mikrofon. Sind sie aus, dann wieder einschalten. Die App
erkennt das nicht.

## Was die App im Ordner von Equalizer APO ändert

Der Ordner ist meist `C:\Program Files\EqualizerAPO\config`. Sobald Equalizer APO installiert
ist, richtet die App ihn ein (beim nächsten Start, beim Öffnen des kleinen Fensters oder mit
„Erneut prüfen“), **auch wenn beide EQs aus sind**:

- Sie legt die eigene Datei **`mmx200-companion.txt`** an. Dort stehen die EQ-Werte. Die
  Datei wird immer wieder neu geschrieben; was du darin änderst, geht verloren.
- In **`config.txt`** setzt sie ganz oben die Zeile `Include: mmx200-companion.txt` ein.
  Steht diese schon als erste wirksame Zeile da, bleibt sie, wo sie ist; doppelte werden
  entfernt. In manchen Dateien steht sie erst in der zweiten Zeile, zum Beispiel unter
  `# MMX 200 Companion`. Das ist Absicht; lass die Zeile darüber stehen.
- **Nur beim ersten Einrichten** und nur, wenn `config.txt` noch so ist, wie Equalizer APO
  sie mitliefert: Sie kommentiert die Beispielzeilen aus (`# ` davor), also `Preamp: -6 dB`,
  `Include: example.txt` und die `GraphicEQ:`-Zeile. Hattest du die Datei schon selbst
  geändert, bleibt alles Übrige unangetastet. Deine Einträge wirken dann zusätzlich; das
  Fenster „Equalizer“ weist darauf hin.
- Vor der ersten Änderung sichert sie die Datei als **`config.txt.mmx200-backup`**. Diese
  Sicherung wird nie überschrieben.

## Den EQ ganz entfernen

Soll der EQ nur nicht mehr wirken, genügt es, beide EQ-Schalter in der App auszuschalten.
**Dafür muss der Dongle eingesteckt sein**, sonst sind die Schalter nicht zu sehen oder
gesperrt. Ohne Dongle: die App beenden und in `config.txt` die Zeile
`Include: mmx200-companion.txt` löschen. Beim nächsten Start trägt die App sie wieder ein.

Ganz entfernen:

1. Soll die App nicht wieder starten, in den Einstellungen „Mit Windows starten“ ausschalten.
2. **Die App beenden** (Rechtsklick, „Beenden“). Läuft sie noch, kann sie die Zeile
   wieder eintragen.
3. Im Ordner von Equalizer APO **eines** von beidem:
   - in `config.txt` die Zeile `Include: mmx200-companion.txt` löschen (auskommentierte
     Beispielzeilen bleiben dann auskommentiert), **oder**
   - die Sicherung zurückspielen: `config.txt` löschen und `config.txt.mmx200-backup` in
     `config.txt` umbenennen. Alles, was seit der Sicherung an `config.txt` geändert wurde,
     ist dann weg. Gibt es keine Sicherung, nimm den ersten Weg.
4. `mmx200-companion.txt` löschen.

Startest du die App später wieder und Equalizer APO oder sein Konfigurationsordner ist noch
da, richtet sie alles erneut ein.

## Mithören

- Im kleinen Fenster bei „Mithören“ den Schalter einschalten; der Regler bestimmt, wie laut.
- **Eine Verzögerung lässt sich nicht vermeiden:** Funkstrecke und Windows brauchen Zeit.
- Mithören läuft nur, solange die App läuft, und ist nach jedem Start **aus**. Es geht auch
  aus, wenn der Dongle abgezogen wird oder (mit Statusanzeige) das Headset getrennt ist.
- Den Ton des Mikrofons benutzt die App nur, während Mithören eingeschaltet ist.
- Springt der Schalter gleich wieder auf „Aus“, steht der Grund im Protokoll.

## Diagnose: Mitschnitt für Stufe 2

Öffnen über das kleine Fenster, „Diagnose…“. Das Fenster hört nur zu und sendet nichts an das
Headset. Die App sammelt die Berichte seit ihrem Start, auch bei geschlossenem Fenster
(höchstens 5000 Einträge, gleiche Berichte hintereinander werden gezählt). **Speichere vor
dem Beenden**, sonst ist alles weg.

Vor jeder Aktion ins Feld „Notiz“ schreiben, was du gleich tust, „Notiz setzen“ (oder Enter)
und dann erst handeln:

1. Headset ausschalten, kurz warten, wieder einschalten
2. Stummtaste am Headset kurz drücken, dann noch einmal
3. am Lautstärkerad drehen
4. Augmented Mode ein- und ausschalten (2 Sekunden halten)
5. Ladegerät anschließen und wieder abziehen

Dann **„Speichern unter…“**. Dass bei einer Aktion nichts erscheint, ist auch ein Ergebnis.

**Statusanzeige freischalten:** Sieh nach Schritt 1 in der Spalte „Kanal“ nach Zeilen mit
**FF90**, deren Bytes mit **55** beginnen. Erwartet wird als drittes Byte **01** beim
Ausschalten und **00** beim Einschalten. Passt das, schalte in den Einstellungen „Anzeigen,
ob das Headset verbunden ist“ ein. Danach (und nach jedem Start der App) bleibt es bei
„Status unbekannt“, bis der nächste Bericht kommt, vermutlich beim nächsten Aus- oder
Einschalten des Headsets. Passt es nicht, lass die Einstellung aus.

## Autostart

Beim ersten normalen Start trägt sich die App so ein, dass Windows sie bei der Anmeldung
startet: Wert `Mmx200Companion` unter
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Abschalten: Einstellungen, „Mit Windows
starten“. Hast du die Exe verschoben, starte sie einmal selbst; dann zeigt der Eintrag auf
den neuen Ort.

## Speicherorte

| Was | Wo |
|---|---|
| Einstellungen | `%APPDATA%\Mmx200Companion\settings.json` |
| eigene EQ-Profile | `%APPDATA%\Mmx200Companion\profiles.json` |
| Protokolle (die letzten sieben Tagesdateien) | `%LOCALAPPDATA%\Mmx200Companion\logs` |
| EQ-Dateien | Ordner von Equalizer APO (siehe oben) |
| Systembibliotheken, die die Exe beim Start auspackt | `%TEMP%\.net\Mmx200Companion` |

Solche Pfade kannst du direkt in die Adresszeile des Explorers eingeben. Ist die
Einstellungs- oder Profildatei beschädigt, nimmt die App die Standardwerte und hebt die
defekte Datei mit der Endung `.bad` auf.

## Deinstallieren

1. Beide EQ-Schalter ausschalten, sonst wirkt der EQ ohne die App weiter. Dafür muss der
   Dongle eingesteckt sein. Geht das nicht, ist Schritt 4 nötig.
2. In den Einstellungen „Mit Windows starten“ ausschalten.
3. Die App beenden.
4. Den Ordner von Equalizer APO aufräumen: Schritte 3 und 4 unter
   [Den EQ ganz entfernen](#den-eq-ganz-entfernen). Hast du den EQ in Schritt 1
   ausgeschaltet, kannst du das auch lassen. Ohne Dongle reicht es, in `config.txt` die Zeile
   `Include: mmx200-companion.txt` zu löschen.
5. Die Exe löschen sowie die Ordner `%APPDATA%\Mmx200Companion` und
   `%LOCALAPPDATA%\Mmx200Companion` (und, wenn du magst, `%TEMP%\.net\Mmx200Companion`).

## Für Entwickler

Mit dem .NET 10 SDK: `./build.ps1` testet und baut `dist\Mmx200Companion.exe`, `dotnet test`
lässt nur die Tests laufen.

- `src\`: `…Core` (Logik und ViewModels ohne Windows), `…Windows` (HID, Audio, Registry),
  `…App` (WPF-Oberfläche)
- `tests\` prüft Core; `tools\HidDump` gibt die HID-Berichte in der Konsole aus
- `docs\` enthält Entwurf und Plan

Build-Ausgaben liegen in `out\` statt in `bin\` und `obj\`: Ohne Windows-Langpfade findet
MSBuild Dateien jenseits von 260 Zeichen nicht, was in tief liegenden Ordnern sonst passiert.

`Mmx200Companion.exe --exit-after <Sekunden>` beendet die App von selbst (für automatische
Prüfungen). Solche Läufe und Debug-Builds lassen den Autostart in Ruhe.
