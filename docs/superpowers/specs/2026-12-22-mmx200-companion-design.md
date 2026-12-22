# MMX 200 Companion: Entwurf

Stand: 2026-12-22. Status: Entwurf, noch nicht freigegeben.

## Absicht

Das beyerdynamic MMX 200 wireless hat unter Windows keine Begleitsoftware außer dem
Firmware-Updater. Es fehlen Akkuanzeige, Equalizer, Mikrofon-Einstellungen und eine
zentrale Bedienung. Der Nutzer möchte „alles": Akkuanzeige, EQ für Ausgabe und Mikrofon,
Lautstärkeregelung, Modi umschalten.

Ein Teil davon ist sicher machbar, ein Teil hängt an einem undokumentierten Protokoll.
Dieser Entwurf beschreibt **Stufe 1**: die App mit allem, was sicher geht, plus dem
Mitlese-Werkzeug, das die Grundlage für die Protokollarbeit liefert. Akkuanzeige und
Modi-Umschaltung über den Dongle sind **Stufe 2** und bekommen einen eigenen Entwurf,
sobald Mitschnitte vorliegen.

## Ziele (Stufe 1)

1. Ein Programm im Windows-Infobereich, das beim Anmelden startet (abschaltbar).
2. Verbindungsstatus des Headsets am Symbol erkennbar.
3. Lautstärke und Stummschaltung für Ausgabe und Mikrofon.
4. Equalizer für die Ausgabe und getrennt für das Mikrofon, mit Profilen.
5. Mikrofon-Monitoring (sich selbst hören), ein- und ausschaltbar, mit Pegel.
6. Diagnose-Ansicht: zeichnet auf, was das Headset über die beiden Herstellerkanäle
   meldet, und speichert es als Datei.

## Nicht-Ziele (Stufe 1)

- Akkuanzeige über den Dongle und Umschalten von Modi (Stufe 2).
- Akkustand über Bluetooth auslesen (möglich, aber anderer Verbindungsweg; später).
- Game/Chat-Mix. Bräuchte virtuelle Audiogeräte und damit einen signierten Treiber.
- Firmware-Updates. Bleiben beim offiziellen Update Hub.
- Unterstützung für Kabelbetrieb (Gerät 2E50:002D) und andere Headsets.
- Linux und macOS.

## Anti-Ziele

- **Kein geratener Befehl an den Dongle.** Stufe 1 sendet überhaupt nichts auf den
  Herstellerkanälen. Einer davon ist vermutlich der Firmware-Kanal; ein falscher Befehl
  kann den Dongle unbrauchbar machen.
- Kein Kernel-Treiber, kein eigenes signiertes Audio-Bauteil.
- Die App darf den Ton nicht verschlechtern: fällt sie aus oder wird beendet, läuft das
  Headset wie ohne sie weiter (Ausnahme: der EQ bleibt aktiv, siehe unten, und ist dort
  abschaltbar).
- Kein Auftreten als offizielle beyerdynamic-Software. Name und Info-Dialog sagen
  „inoffiziell"; kein beyerdynamic-Logo.

## Gegebenheiten

Am Zielrechner (Windows 11) gemessen:

- Dongle „beyerdynamic LL Adapter", USB 2E50:002F. Audio läuft über den
  Windows-Standardtreiber: Endpunkte „Lautsprecher (beyerdynamic LL Adapter)" und
  „Mikrofon (beyerdynamic LL Adapter)".
- HID-Schnittstelle MI_00 mit vier Kanälen:

  | Kanal | Usage Page | Eingang | Ausgang |
  |---|---|---|---|
  | COL01 Hersteller | 0xFF99 | 64 Byte | 64 Byte |
  | COL02 Hersteller | 0xFF90 | 64 Byte | laut Deskriptor 64 Byte, aber ohne Ausgabefelder |
  | COL03 Mediensteuerung | 0x000C | 3 Byte | – |
  | COL04 Telefonie | 0x000B | 3 Byte | 3 Byte |

Aus der Recherche, nicht am Gerät überprüft:

- Auf 0xFF90 kommt ein Eingangsbericht mit Kennung 0x55, der den Gerätenamen enthält;
  Byte 2 soll den Verbindungsstatus tragen (0x00 verbunden, 0x01 nicht). Quelle ist ein
  einzelnes Fremdprojekt. **Muss mit der Diagnose-Ansicht bestätigt werden, bevor das
  Symbol sich darauf verlässt.**
- Kein bekannter Befehl für Akkustand, Sidetone oder EQ. Das Headset hat keinen
  bekannten Hardware-EQ.
- Lautstärkerad, Stummschaltung (kurzer Druck) und Augmented Mode (2 s halten) werden
  am Headset bedient. Ob diese Zustände den PC erreichen, ist unbekannt.

Am Rechner fehlen noch: .NET SDK, Equalizer APO. Beides muss installiert werden; das
Herunterladen braucht jeweils die Zustimmung des Nutzers. git ist vorhanden.

## Bauwege

1. **Erst die App, Protokoll parallel (gewählt).** Tray-App mit allem Sicheren; Akku und
   Modi kommen in Stufe 2 dazu. Schnell nutzbar, auch wenn die Protokollarbeit scheitert.
   Vom Nutzer gewählt.
2. **Erst das Protokoll.** Nur Mitlese-Werkzeug und Mitschnitt des Update Hub, App
   danach. Entwurf stünde auf Fakten, aber später Nutzen und möglicherweise „geht nicht".
3. **Eigener Kernel- oder Audiotreiber.** Verworfen: braucht Microsoft-Signatur und kann
   nichts, was Weg 1 nicht auch kann.

## Was der Nutzer sieht

Symbol im Infobereich: Kopfhörer, farbig bei verbundenem Headset, grau bei getrenntem,
mit Warnzeichen, wenn der Dongle fehlt.

Linksklick öffnet ein kleines Fenster über dem Infobereich:

```
┌─────────────────────────────────────────┐
│ MMX 200 wireless            ● verbunden │
├─────────────────────────────────────────┤
│ Ausgabe   ▁▁▁▁▁▁▁▁▁▁●▁▁▁▁  68 %   [🔊] │
│ Mikrofon  ▁▁▁▁▁▁▁▁▁▁▁▁●▁▁  80 %   [🎤] │
│ Mithören  ▁▁▁▁●▁▁▁▁▁▁▁▁▁▁  [ aus ]     │
├─────────────────────────────────────────┤
│ EQ Ausgabe   [ Profil: Shooter     ▾ ] │
│ EQ Mikrofon  [ Profil: Klar        ▾ ] │
├─────────────────────────────────────────┤
│ Equalizer…   Diagnose…   Einstellungen… │
└─────────────────────────────────────────┘
```

Rechtsklick: Menü mit Stumm, EQ an/aus, Einstellungen, Beenden.

**Equalizer-Fenster:** zwei Reiter (Ausgabe, Mikrofon). Je Reiter: An/Aus, Vorverstärkung,
grafischer EQ mit 10 Bändern (31 Hz bis 16 kHz, ±12 dB), Profil wählen, speichern,
umbenennen, löschen, zurücksetzen. Mitgelieferte Profile: Neutral, Bass, Shooter
(Schritte betont), Stimme klar (Mikrofon). Änderungen wirken sofort.

**Diagnose-Fenster:** laufende Liste der eingehenden Berichte aller vier Kanäle (beide
Herstellerkanäle, Mediensteuerung und Telefonie, soweit Windows das Mitlesen zulässt)
mit Zeitstempel, Kanal und Bytes als Hex; gleiche Berichte in Folge werden zusammengefasst.
Feld für eine Notiz („Akku lädt jetzt", „Augmented Mode an"), die als Marke in den
Mitschnitt geht. Knopf „Speichern" schreibt eine Textdatei. Dieses Fenster sendet nichts.

**Einstellungen:** mit Windows starten, Lautstärke-Schutz (Ausgabe nach dem Verbinden
auf höchstens X % begrenzen, Standard aus), Sprache folgt Windows (Deutsch, Englisch).

## Regeln

- **Geräteerkennung:** über USB 2E50:002F und die Usage Pages, nie über Gerätenamen.
  Dongle an- und abstecken zur Laufzeit wird erkannt.
- **Audio-Endpunkte:** die App regelt nur die beiden Endpunkte des Dongles, nie das
  Standardgerät, falls das ein anderes ist.
- **Lautstärke:** die App ist eine Ansicht auf die Windows-Lautstärke. Änderungen am
  Windows-Regler erscheinen sofort in der App. Ob das Rad am Headset die
  Windows-Lautstärke verstellt oder nur intern regelt, ist ungeprüft; regelt es intern,
  sieht die App es nicht.
- **EQ:** gerechnet wird in Equalizer APO. Die App schreibt eine eigene Datei
  `mmx200-companion.txt` in dessen Konfigurationsordner (Pfad aus dem Registry-Wert
  `ConfigPath`, ohne Adminrechte beschreibbar) und trägt einmalig eine `Include:`-Zeile
  **am Anfang** von `config.txt` ein, damit kein fremder `Device:`-Filter sie überspringt.
  In der eigenen Datei werden Ausgabe und Mikrofon über die Endpunkt-Kennung getrennt
  angesprochen, weil der Gerätename „LL Adapter" auf beide passt. Der EQ wirkt auch bei
  beendeter App weiter; „EQ aus" schreibt eine leere Regel.
- **Standardinhalt von `config.txt`** (meine Festlegung): Equalizer APO liefert eine
  Vorverstärkung von −6 dB und ein Beispielprofil mit Bassanhebung mit. Ist `config.txt`
  beim Einrichten noch im Auslieferungszustand, kommentiert die App diese Zeilen aus und
  legt vorher eine Sicherungskopie an. Wurde die Datei schon verändert, bleibt sie bis
  auf die `Include:`-Zeile unangetastet, und die App weist darauf hin, dass andere
  Einträge den Klang beeinflussen können.
- **Folgen von Equalizer APO** (Zustimmung des Nutzers nötig): die Installation braucht
  Adminrechte und eventuell einen Neustart, und der Installer schaltet laut Prüfung
  systemweit den geschützten Audiomodus von Windows ab (`DisableProtectedAudioDG=1`).
- **Equalizer APO fehlt oder ist nicht für den Adapter aktiviert:** die EQ-Bereiche
  zeigen statt der Regler eine Erklärung mit den Schritten zur Einrichtung. Der Rest der
  App funktioniert ohne.
- **Mithören:** Mikrofon wird aufgenommen und auf der Ausgabe wiedergegeben. Die
  Verzögerung ist hörbar (Funkstrecke plus Windows-Puffer); die App nennt das beim
  ersten Einschalten. Beim Trennen des Headsets schaltet es ab.
- **Verbindungsstatus** (meine Festlegung): Die Bestätigung des 0x55-Berichts gehört zu
  Stufe 1. Sobald die Diagnose-Ansicht läuft, gibt es einen Prüfpunkt mit dem Nutzer:
  Headset aus- und einschalten, Mitschnitt ansehen. Das Symbol kennt vier Zustände:
  Dongle fehlt, Headset verbunden, Headset getrennt, unbekannt. „Unbekannt" gilt nach
  dem App-Start, bis der erste Statusbericht kommt, denn der Bericht kommt vermutlich
  nur beim Ein- und Ausschalten. Die App öffnet nicht das Mikrofon, um den Zustand zu
  erraten. Bestätigt sich der Bericht nicht, bleibt es bei „Dongle vorhanden / fehlt",
  und Mithören-Abschaltung und Lautstärke-Schutz hängen am An- und Abstecken des Dongles.
- **Fehler:** kein Dialog für Vorübergehendes. Status steht im Fenster, Einzelheiten im
  Protokoll unter `%LOCALAPPDATA%\Mmx200Companion\logs`.

## Wie es gebaut wird (meine Festlegungen)

- C# auf .NET 10 (LTS), WPF, ein Prozess, keine Administratorrechte im Betrieb.
- HID-Zugriff über direkte Windows-Aufrufe, in Stufe 1 ausschließlich mit Leserecht
  geöffnet (`GENERIC_READ`). Keine HID-Bibliothek, weil gängige Varianten mit
  Schreibrecht öffnen.
- Die App ist für diesen einen Rechner gedacht (meine Annahme): keine Code-Signatur,
  keine Weitergabe an andere.
- Audio über die Windows-Core-Audio-Schnittstelle (NAudio): Lautstärke, Stumm,
  Änderungsbenachrichtigungen, WASAPI für das Mithören.
- Infobereich-Symbol über H.NotifyIcon.Wpf.
- Einstellungen und Profile als JSON unter `%APPDATA%\Mmx200Companion`.
- Aufteilung in vier Teile mit klaren Grenzen, jeweils hinter einer Schnittstelle, damit
  ohne Headset getestet werden kann:
  - `Device`: Dongle finden, Berichte lesen, Verbindungsstatus.
  - `Audio`: Endpunkte, Lautstärke, Mithören.
  - `Equalizer`: Profile, Erzeugen der Equalizer-APO-Datei, Erkennen der Installation.
  - `App`: Fenster, Infobereich, Einstellungen.
- Tests zuerst für alles mit Logik: EQ-Datei-Erzeugung, Bearbeiten von `config.txt`,
  Bericht-Auswertung, Profile, Einstellungen. Geräte- und Audiozugriff werden gegen
  Attrappen getestet und am echten Headset von Hand geprüft.
- Auslieferung: eigenständige EXE in einem Ordner, kein Installer in Stufe 1.

## Dem Bauenden überlassen

- Genaue Fenstergestaltung, Symbole, Farben.
- Filtertyp und Güte der 10 Bänder, Werte der mitgelieferten Profile.
- Puffergrößen beim Mithören (Ziel: so kurz wie stabil möglich).
- Dateiformat des Diagnose-Mitschnitts, solange es als Text lesbar ist.

## Offen für Stufe 2

Mit Mitschnitten aus der Diagnose-Ansicht und einem USB-Mitschnitt des Update Hub wird
geklärt, ob Akkustand, Stummschaltung und Modus auslesbar und ob Modi vom PC aus
schaltbar sind. Erst dann wird entschieden, welche Befehle die App senden darf.

Die Aussichten für den Akkustand über den Dongle sind gedämpft: Ein Fremdprojekt hat
gezielt danach gesucht und ihn nur über Bluetooth gefunden. Der Akkustand über
Bluetooth ist deshalb der wahrscheinlichere Weg zu einer Akkuanzeige.
