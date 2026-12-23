# MMX 200 Companion: Abschlussbericht Stufe 1

Stand: 23.12.2026. Zweig `mmx200-companion`, nichts gepusht, `main` unverändert.

## Was fertig ist

Die App ist gebaut und liegt als eine Datei in `dist\Mmx200Companion.exe` (166 MB, bringt .NET selbst mit).
Sie kann: Lautstärke und Stumm für Ausgabe und Mikrofon des Dongles, Equalizer für beide Seiten über Equalizer APO, Mithören des eigenen Mikrofons, Verbindungsanzeige, Diagnose-Mitschnitt, Einstellungen, Autostart, Deutsch und Englisch.

Geprüft durch Tests und Code-Prüfungen, nicht durch einen Menschen:

- 514 automatische Tests grün, Build ohne Warnungen.
- Testlauf der fertigen EXE: Dongle und beide Audio-Endpunkte gefunden, sauberes Beenden, kein Autostart-Eintrag angelegt.
- Kein Code-Pfad kann an den Dongle schreiben. Lautstärke, Stumm und Mithören wirken nur auf die beiden Endpunkte des Dongles.

## Was nur du tun kannst

**Vor dem ersten normalen Start:** Kopiere `dist\Mmx200Companion.exe` an einen festen Ort, zum Beispiel `C:\Tools\Mmx200Companion\`. Der Projektordner ist ein temporärer Arbeitsordner, und der Autostart merkt sich den Pfad der EXE. Beim ersten normalen Start trägt sich die App in den Autostart ein (abschaltbar in den Einstellungen).

**Equalizer APO installieren** (nur für den EQ nötig), Schritte stehen in der `README.md`. Wichtig:

- Die Installation braucht Administratorrechte und schaltet laut Quelltext den geschützten Audiomodus von Windows systemweit ab.
- Im Configurator „beyerdynamic LL Adapter" bei Wiedergabe **und** Aufnahme anhaken.
- Vor dem ersten App-Start danach die Lautstärke herunterdrehen: Die App kommentiert die Beispielzeilen von Equalizer APO aus, darunter eine Absenkung um 6 dB. Alle in Equalizer APO aktivierten Geräte werden dadurch lauter.

**Prüfliste mit Headset:**

- [ ] Tray-Symbol sichtbar, scharf, auf der Taskleiste lesbar; Tooltip zeigt Name und Zustand.
- [ ] Linksklick öffnet das kleine Fenster, zweiter Klick, Escape oder Klick daneben schließt es.
- [ ] Rechtsklick-Menü: jeder Eintrag funktioniert.
- [ ] Regler für Ausgabe und Mikrofon bewegen die Windows-Lautstärke und umgekehrt; beide Stumm-Knöpfe.
- [ ] Mithören: hörbar, Pegel wirkt, Hinweis erscheint beim ersten Mal, bei Pegel 0 still, aus heißt aus.
- [ ] Dongle abziehen: Symbol mit Warnzeichen, Fenster gesperrt mit Begründung. Einstecken: alles wieder da.
- [ ] Hell/Dunkel in Windows umschalten, während die App läuft.
- [ ] Nach der Installation von Equalizer APO: „Erneut prüfen", beide EQs nach Gehör (zum Beispiel +12 dB bei 62 Hz), eigene Profile speichern, umbenennen, löschen.
- [ ] Autostart: Rechner kalt starten und anmelden, mehrmals. Erscheint das Symbol jedes Mal?
- [ ] Standby und Aufwachen mit eingestecktem Dongle: Funktionieren Anzeige und Regler danach?
- [ ] Vor einem Firmware-Update mit dem Update Hub die App beenden.

**Mitschnitt für Stufe 2** (Akku, Modi): Diagnose-Fenster öffnen, vor jeder Aktion eine Notiz setzen, dann nacheinander: Headset aus und an, Stumm-Taste, Lautstärkerad, Augmented Mode, Ladekabel anstecken. Danach „Speichern unter…". Aus dieser Datei ergibt sich, ob der Dongle Verbindung und Akkustand meldet. Erst danach lässt sich die Einstellung für die Verbindungsmeldung als Standard einschalten; bis dahin zeigt die App im Zweifel „unbekannt".

## Was noch offen ist

- **Equalizer APO am echten System:** Die Anbindung ist nur gegen den veröffentlichten Quelltext von Equalizer APO getestet. Auf diesem Rechner war es nicht installiert. Offen: Erkennung in der Registry, Schreibrechte ohne Admin, Vergleich mit der echten `config.txt`, Erkennung von abgeschalteten Audioverbesserungen und einer Deinstallation.
- **Verbindungsmeldung:** In 45 Sekunden Mitschnitt kam keine einzige Meldung vom Dongle. Ob die angenommene Statusmeldung existiert, ist unbestätigt.
- **Akkustand und Modi:** nicht enthalten. Dafür muss das Protokoll des Dongles bekannt sein (Stufe 2).
- **Neustart des Windows-Audiodienstes:** Ein nicht benutzter Regler wird erst bei der nächsten Benutzung erneuert. Ungetestet.

## Entscheidungen, die ich für dich getroffen habe

Jede lässt sich zurücknehmen; dahinter steht, was es kostet, falls sie falsch war.

1. **R1** Der erste Test prüft etwas Echtes statt „immer wahr". Kosten: keine.
2. **R2** Reihenfolge der Aufgaben geändert, damit die fehlende Equalizer-APO-Installation nichts aufhält. Kosten: keine.
3. **R3** Die Auswertung der Verbindungsmeldung gehört dem Haupt-ViewModel und folgt der Einstellung. Kosten: kleiner Umbau.
4. **R4** Jede Aufgabe gilt erst mit Build ohne Warnungen und grünen Tests als fertig. Kosten: keine.
5. **R5** Eigene Aufnahmeschleife für das Mithören statt der von NAudio, weil deren Thread die App zum Absturz bringen kann, wenn der Audiodienst stoppt. Kosten: etwa 30 Zeilen mehr Code.
6. **R6** Equalizer-Anbindung jetzt gegen den Quelltext gebaut, Prüfung am echten System später. Kosten: Anpassungen, falls die echte Installation abweicht.
7. **R7** Hat die `config.txt` eine Byte-Order-Marke, bleibt sie auf einer Kommentarzeile, weil Equalizer APO die erste Zeile sonst ignoriert. Kosten: eine Kommentarzeile mehr.
8. **R8** Unsere Include-Zeile wird so erkannt, wie Equalizer APO selbst sie liest (Groß-/Kleinschreibung). Kosten: schlimmstenfalls eine doppelte Zeile.
9. **R9** Entwicklungs-Builds fassen den Autostart nie an; bei unlesbarer Einstellungsdatei wird er nicht verändert. Kosten: Autostart ist erst mit der fertigen EXE geprüft.
10. **R10** Der EQ bleibt bei abgezogenem Dongle erhalten (letzte bekannte Geräte-ID wird gespeichert). Kosten: ein wirkungsloser Block für ein Gerät, das es nicht mehr gibt.
11. **R11** Härtungen nicht in die App-Hülle gemischt, sondern der Schlussprüfung überlassen. Kosten: eine Runde später.
12. **R12** Automatische Testläufe der fertigen EXE fassen den Autostart nie an. Kosten: keine.
13. **R13** In die letzte Nachbesserung kamen nur Absturz, falsche Anzeige und falsche Anleitung; Schönheitsfehler bleiben unten als bekannt stehen.

Abweichung vom Entwurf: Das Tray-Menü hat zwei Einträge „EQ Ausgabe" und „EQ Mikrofon" statt eines gemeinsamen.

## Bekannte Kleinigkeiten, bewusst nicht behoben

- Fehlertexte aus dem Kern erscheinen teils englisch in deutschen Meldungen; die Namen der eingebauten Profile sind nicht übersetzt.
- „Löschen" entfernt ein eigenes EQ-Profil sofort, ohne Rückfrage.
- „Geprüft um …" im Einrichtungshinweis kann kurz erscheinen, bevor die Prüfung fertig ist.
- Diagnose-Liste: Ende-Taste braucht selten einen zweiten Druck; Mausrad nach unten am Listenende stoppt selten das Mitlaufen; bei vollem Protokoll (5000 Einträge) verschiebt sich eine hochgescrollte Ansicht.
- Löschen oder Zurücksetzen meldet Erfolg, auch wenn `profiles.json` unlesbar ist (gelöscht wird dann nichts).
- Von Hand beschädigte Einträge in `profiles.json` gehen beim nächsten Speichern verloren.
- Nach Abziehen und Einstecken wird eine fehlende Include-Zeile erst bei der nächsten Änderung oder beim Neustart wiederhergestellt.
- Ist `settings.json` beim Start beschädigt, gelten Standardwerte (EQ aus) auch in Equalizer APO; die alte Datei bleibt als `.bad` erhalten.
- Temporäre Dateien werden vor dem Umbenennen nicht auf die Platte gezwungen (Stromausfall-Randfall).
- Wiederholte Protokollzeilen bei dauerhaftem Fehler der Geräteaufzählung; unbekannte Kanäle werden alle 2 Sekunden erneut lesend geöffnet.
- Mithören: Ein verspätetes Stopp-Signal kann einen gerade neu gestarteten Lauf beenden (Anzeige stimmt dann: aus).
- Für das Mithören und die Windows-Anbindung gibt es keine automatischen Tests; sie brauchen echte Hardware.
- Die Einzeldatei entpackt Laufzeitteile nach `%TEMP%\.net\Mmx200Companion`.
- Die EXE ist nicht signiert; Windows SmartScreen kann beim ersten Start warnen.
- Lautstärkeschutz: Wird ein Regler nach einem fehlgeschlagenen Audio-Aufruf intern erneuert, greift der Schutz erneut und senkt die Lautstärke auf den Grenzwert. Es wird nur leiser, nie lauter.
- Nach einem Neustart des Windows-Audiodienstes kann ein noch nicht benutzter Regler einen veralteten Zustand zeigen, bis er einmal benutzt wird. Im ungünstigsten Fall steht das Mikrofon auf „stumm", obwohl ein anderes Programm es wieder eingeschaltet hat.
