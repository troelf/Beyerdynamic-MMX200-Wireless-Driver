# MMX 200 Companion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eine inoffizielle Windows-Tray-App für das beyerdynamic MMX 200 wireless mit Lautstärke, EQ für Ausgabe und Mikrofon, Mithören, Verbindungsstatus und Diagnose-Mitschnitt.

**Architecture:** Drei Projekte. `Core` enthält alle Logik und die ViewModels ohne Windows-Abhängigkeit und ist vollständig testbar. `Windows` setzt die Schnittstellen aus `Core` gegen HID, Core Audio und Registry um. `App` ist die WPF-Hülle mit Tray-Symbol und Fenstern.

**Tech Stack:** C# / .NET 10 (LTS), WPF, NAudio, H.NotifyIcon.Wpf, xUnit. Equalizer APO als externer EQ-Rechenkern.

**Spec:** `docs/superpowers/specs/2026-12-22-mmx200-companion-design.md`

## Global Constraints

- Stufe 1 sendet **nichts** an den Dongle. HID-Handles werden nur mit `GENERIC_READ` geöffnet. Kein Aufruf von `WriteFile`, `HidD_SetOutputReport` oder `HidD_SetFeature` im gesamten Code.
- Geräteerkennung nur über USB `VID 0x2E50`, `PID 0x002F` und Usage Pages, nie über Gerätenamen.
- Die App regelt nur die beiden Audio-Endpunkte des Dongles, nie das Windows-Standardgerät als solches.
- Keine Administratorrechte im Betrieb. Kein Kernel-Treiber, kein eigenes Audio-Bauteil.
- Zielplattform `net10.0` (Core, Tests) und `net10.0-windows` (Windows, App), `win-x64`.
- Root-Namespace und Ordnername `Mmx200Companion`. Anzeigename „MMX 200 Companion (inoffiziell)". Kein beyerdynamic-Logo.
- Einstellungen und Profile: `%APPDATA%\Mmx200Companion`. Protokolle: `%LOCALAPPDATA%\Mmx200Companion\logs`.
- EQ-Datei: `mmx200-companion.txt` im Equalizer-APO-Konfigurationsordner (Pfad aus Registry-Wert `ConfigPath` unter `HKLM\SOFTWARE\EqualizerAPO`).
- Oberfläche Deutsch und Englisch, Sprache folgt Windows. Zahlen in erzeugten Dateien immer mit Punkt als Dezimaltrenner.
- Keine Fehlerdialoge für Vorübergehendes; Status im Fenster, Einzelheiten im Protokoll.
- Commits enden mit `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- Testlauf: `dotnet test` im Wurzelordner; jeder Task endet mit grünem Gesamtlauf.

## Review Focus

1. **Dongle wird im Betrieb abgezogen oder an anderem Anschluss wieder eingesteckt.** Erwartet: kein Absturz, Symbol „Dongle fehlt", nach dem Einstecken wieder „unbekannt", Mithören stoppt. (Tests in Task 2 und 9, Handprüfung in Task 3.)
2. **`config.txt` wurde von Hand oder von einem anderen Programm verändert** (unsere Zeile fehlt, steht weiter unten, Datei hat BOM, CRLF, keinen Zeilenumbruch am Ende). Erwartet: unsere Zeile steht danach genau einmal am Anfang, alles andere bleibt Byte für Byte erhalten. (Task 7.)
3. **`settings.json` oder `profiles.json` ist beschädigt oder halb geschrieben.** Erwartet: Start mit Standardwerten, defekte Datei bleibt als `.bad` erhalten. (Task 5.)
4. **Deutsches Windows mit Dezimalkomma.** Erwartet: EQ-Datei enthält `2.5 dB`, nie `2,5 dB`. (Task 6.)
5. **Unerwartete HID-Berichte** (kürzer als 3 Byte, Kennung 0x55 mit unbekanntem Statusbyte, 0x55 auf falschem Kanal). Erwartet: werden ignoriert, Zustand bleibt. (Task 2.)

---

## Dateistruktur

```
Mmx200Companion.sln
src/Mmx200Companion.Core/
  Device/      HidChannel.cs, HidReport.cs, LinkState.cs, LinkStateTracker.cs,
               IDongleMonitor.cs, DiagnosticLog.cs
  Audio/       IAudioEndpoints.cs, IVolumeControl.cs, ISidetone.cs,
               VolumeGuard.cs, SidetoneController.cs
  Equalizer/   EqProfile.cs, EqConfigWriter.cs, ConfigTxtEditor.cs, IApoLocator.cs,
               EqualizerService.cs, ProfileStore.cs
  Settings/    AppSettings.cs, SettingsStore.cs, IAutostart.cs
  ViewModels/  MainViewModel.cs, EqualizerViewModel.cs, DiagnosticViewModel.cs,
               SettingsViewModel.cs
src/Mmx200Companion.Windows/
  Device/      HidNative.cs, HidDongleMonitor.cs
  Audio/       DongleAudioEndpoints.cs, EndpointVolumeControl.cs, WasapiSidetone.cs
  Equalizer/   RegistryApoLocator.cs
  Settings/    RunKeyAutostart.cs
  FileLogger.cs
src/Mmx200Companion.App/
  App.xaml(.cs), TrayIcon.cs, FlyoutWindow.xaml, EqualizerWindow.xaml,
  DiagnosticWindow.xaml, SettingsWindow.xaml, Resources/Strings.resx, Strings.de.resx
tests/Mmx200Companion.Core.Tests/   eine Testdatei je Klasse aus Core
tools/HidDump/                      Konsolenprogramm für die Handprüfung in Task 3
```

---

### Task 1: Werkzeuge und Projektgerüst

**Files:** Create: `Mmx200Companion.sln`, die vier Projektdateien, `.gitignore`, `tests/Mmx200Companion.Core.Tests/SmokeTests.cs`

**Interfaces:** Produces: Projektnamen und Verweise wie in der Dateistruktur. `Windows` verweist auf `Core`; `App` auf beide; `Core.Tests` auf `Core`.

- [ ] **Step 1:** .NET 10 SDK installieren: `winget install Microsoft.DotNet.SDK.10`. Prüfen: `dotnet --list-sdks` zeigt `10.`.
- [ ] **Step 2:** `git init`, `.gitignore` für .NET (`bin/`, `obj/`, `dist/`, `*.user`).
- [ ] **Step 3:** Solution und Projekte anlegen (`classlib` für Core und Windows, `wpf` für App, `xunit` für Tests), `Nullable` und `TreatWarningsAsErrors` an. NuGet: NAudio in `Windows`, H.NotifyIcon.Wpf in `App`.
- [ ] **Step 4:** `SmokeTests.Solution_builds()` mit `Assert.True(true)`. Run: `dotnet test`. Expected: 1 passed.
- [ ] **Step 5:** Commit „scaffold solution".

### Task 2: Berichte und Verbindungszustand

**Files:** Create: `Core/Device/HidChannel.cs`, `HidReport.cs`, `LinkState.cs`, `LinkStateTracker.cs`, `IDongleMonitor.cs`. Test: `LinkStateTrackerTests.cs`

**Interfaces:** Produces:
```csharp
public enum HidChannel { VendorCommand /*0xFF99*/, VendorStatus /*0xFF90*/, Consumer /*0x000C*/, Telephony /*0x000B*/ }
public sealed record HidReport(DateTimeOffset Time, HidChannel Channel, byte[] Data);
public enum LinkState { DongleMissing, Unknown, Connected, Disconnected }
public sealed class LinkStateTracker {
    public LinkStateTracker(bool trustStatusReport);
    public LinkState State { get; }               // Start: DongleMissing
    public event Action<LinkState>? Changed;      // nur bei echter Änderung
    public void OnPresenceChanged(bool present);
    public void OnReport(HidReport report);
}
public interface IDongleMonitor : IDisposable {
    bool IsPresent { get; }
    event Action<bool>? PresenceChanged;
    event Action<HidReport>? ReportReceived;
    void Start();
}
```
Regel: ein Bericht auf `VendorStatus` mit `Data.Length >= 3` und `Data[0] == 0x55` setzt bei `Data[2] == 0x00` `Connected`, bei `0x01` `Disconnected`. Alles andere wird ignoriert. Mit `trustStatusReport == false` werden Berichte nie ausgewertet.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Starts_DongleMissing()                      // State == DongleMissing
[Fact] void Presence_true_gives_Unknown()
[Fact] void Presence_false_gives_DongleMissing_from_any_state()
[Fact] void Replug_resets_Connected_to_Unknown()        // true, 0x55/00, false, true -> Unknown
[Fact] void Report_55_xx_00_gives_Connected()           // Data {0x55,0x6B,0x00}
[Fact] void Report_55_xx_01_gives_Disconnected()
[Theory] void Ignored_reports_keep_state(...)           // {0x55,0x6B}, {0x55,0x6B,0x02}, {0x54,0,0},
                                                        // {0x55,0,0} auf VendorCommand, leeres Array
[Fact] void Untrusted_tracker_ignores_status_reports()  // trust=false, 0x55/00 -> Unknown
[Fact] void Report_while_DongleMissing_is_ignored()
[Fact] void Changed_fires_once_per_change()             // zweimal 0x55/00 -> ein Ereignis
```
- [ ] **Step 2:** Run: `dotnet test --filter LinkStateTrackerTests`. Expected: FAIL (Typen fehlen).
- [ ] **Step 3:** Typen und `LinkStateTracker` umsetzen.
- [ ] **Step 4:** Run erneut. Expected: PASS.
- [ ] **Step 5:** Commit „link state tracker".

### Task 3: HID-Leser für Windows

**Files:** Create: `Windows/Device/HidNative.cs`, `HidDongleMonitor.cs`, `tools/HidDump/Program.cs`. Test: `HidPathTests.cs` (in Core.Tests ist kein Windows-Code erlaubt, daher liegt `HidPath` in `Core/Device/HidPath.cs`)

**Interfaces:** Consumes: `IDongleMonitor`, `HidReport`, `HidChannel` aus Task 2. Produces:
```csharp
public static class HidPath { public static bool TryParseIds(string devicePath, out ushort vid, out ushort pid); }
public sealed class HidDongleMonitor : IDongleMonitor   // in Windows
public static class UsagePageMap { public static HidChannel? FromUsagePage(ushort page); } // in Core
```
Festlegungen: Geräte über `SetupDiGetClassDevs` mit der HID-Schnittstellen-GUID aufzählen, auf `2E50:002F` filtern, Kanal über `HidP_GetCaps().UsagePage` bestimmen. Öffnen mit `CreateFile(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, …, FILE_FLAG_OVERLAPPED)`. Lesegröße ist `InputReportByteLength`. Ein Kanal, der sich nicht öffnen lässt, wird protokolliert und übersprungen. Anwesenheit alle 2 s neu prüfen; Lesefehler schließen alle Handles und melden `PresenceChanged(false)`. `ReportReceived` kommt auf einem Hintergrund-Thread.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Parses_ids_from_path()   // @"\\?\hid#vid_2e50&pid_002f&mi_00&col02#8&1cb5be5f&0&0001#{4d1e55b2-…}" -> 0x2E50, 0x002F
[Fact] void Parses_uppercase_path()
[Fact] void Rejects_path_without_ids()                  // false
[Theory] void Maps_usage_pages(...)                     // 0xFF99->VendorCommand, 0xFF90->VendorStatus,
                                                        // 0x000C->Consumer, 0x000B->Telephony, 0x0001->null
```
- [ ] **Step 2:** Run: `dotnet test --filter "HidPathTests|UsagePageMapTests"`. Expected: FAIL.
- [ ] **Step 3:** `HidPath`, `UsagePageMap`, `HidNative` (P/Invoke) und `HidDongleMonitor` umsetzen.
- [ ] **Step 4:** Run erneut. Expected: PASS.
- [ ] **Step 5:** `tools/HidDump`: startet `HidDongleMonitor`, schreibt je Bericht `Zeit Kanal Hex` auf die Konsole.
- [ ] **Step 6: Handprüfung am Gerät.** Run: `dotnet run --project tools/HidDump`. Expected: Zeile „dongle present", vier geöffnete Kanäle oder ein Protokolleintrag je verweigertem Kanal; Dongle abziehen ergibt „dongle missing" ohne Absturz, Einstecken ergibt wieder „dongle present".
- [ ] **Step 7:** Prüfen: `git grep -nE "WriteFile|HidD_SetOutputReport|HidD_SetFeature|GENERIC_WRITE" -- src tools` liefert keine Treffer. Commit „hid dongle monitor".

### Task 4: Diagnose-Mitschnitt

**Files:** Create: `Core/Device/DiagnosticLog.cs`. Test: `DiagnosticLogTests.cs`

**Interfaces:** Consumes: `HidReport`. Produces:
```csharp
public sealed record DiagnosticEntry(DateTimeOffset Time, HidChannel? Channel, byte[]? Data, string? Note, int Count);
public sealed class DiagnosticLog {
    public const int MaxEntries = 5000;
    public IReadOnlyList<DiagnosticEntry> Entries { get; }
    public event Action? Changed;
    public void Add(HidReport report);
    public void AddNote(string text, DateTimeOffset time);
    public void Clear();
    public string ExportText();
}
```
Zeilenformat im Export: `HH:mm:ss.fff  FF90  x3  55 6B 00 …` (Kanal als Usage Page vierstellig hex, `xN` nur bei `Count > 1`), Notizen als `HH:mm:ss.fff  NOTE  <Text>`. Kopfzeile: `MMX 200 Companion diagnostic log`.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Identical_consecutive_reports_collapse()    // 3x gleicher Bericht -> 1 Eintrag, Count 3, Zeit des ersten
[Fact] void Different_channel_does_not_collapse()
[Fact] void Note_breaks_collapsing()                    // Bericht, Notiz, gleicher Bericht -> 3 Einträge
[Fact] void Oldest_entries_dropped_beyond_max()         // 5001 verschiedene -> 5000, erster fehlt
[Fact] void Export_formats_report_line()                // "12:00:00.000  FF90  x2  55 6B 00"
[Fact] void Export_formats_note_line()                  // "12:00:01.000  NOTE  Akku lädt"
[Fact] void Empty_note_is_ignored()
```
- [ ] **Step 2:** Run `dotnet test --filter DiagnosticLogTests`. Expected: FAIL.
- [ ] **Step 3:** Umsetzen; threadsicher, weil Berichte vom Hintergrund-Thread kommen.
- [ ] **Step 4:** Run. Expected: PASS. **Step 5:** Commit „diagnostic log".

### Task 5: Einstellungen und Profile

**Files:** Create: `Core/Settings/AppSettings.cs`, `SettingsStore.cs`, `Core/Equalizer/EqProfile.cs`, `ProfileStore.cs`. Test: `SettingsStoreTests.cs`, `ProfileStoreTests.cs`

**Interfaces:** Produces:
```csharp
public sealed record EqProfile(string Name, double PreampDb, IReadOnlyList<double> GainsDb) {
    public static readonly int[] BandsHz = {31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000};
    public const double MaxGainDb = 12, MinPreampDb = -24, MaxPreampDb = 12;
    public EqProfile Normalized();   // 10 Werte, Gains auf ±12, Preamp auf −24…+12 begrenzt
}
public enum EqTarget { Output, Mic }
public sealed record EqSelection(bool Enabled, string ProfileName);
public sealed record AppSettings {
    public bool StartWithWindows { get; init; } = true;
    public bool VolumeGuardEnabled { get; init; } = false;
    public int VolumeGuardPercent { get; init; } = 50;       // 5…100
    public bool TrustLinkReport { get; init; } = false;
    public EqSelection OutputEq { get; init; } = new(false, "Neutral");
    public EqSelection MicEq { get; init; } = new(false, "Neutral");
    public double SidetoneLevel { get; init; } = 0.3;         // 0…1
    public bool SidetoneNoticeShown { get; init; } = false;
}
public sealed class SettingsStore { public SettingsStore(string dir); public AppSettings Load(); public void Save(AppSettings s); }
public sealed class ProfileStore {
    public ProfileStore(string dir);
    public IReadOnlyList<EqProfile> For(EqTarget target);     // eingebaute zuerst, dann eigene nach Name
    public bool IsBuiltIn(string name);
    public EqProfile Get(EqTarget target, string name);       // unbekannt -> Neutral
    public void Save(EqTarget target, EqProfile profile);     // legt an oder überschreibt eigenes Profil
    public void Rename(EqTarget target, string oldName, string newName);
    public void Delete(EqTarget target, string name);
}
```
Eingebaute Profile: Ausgabe `Neutral`, `Bass`, `Shooter`; Mikrofon `Neutral`, `Stimme klar`. Werte legt der Umsetzende fest; `Neutral` ist überall 0 dB. Namensregel: getrimmt 1–40 Zeichen, eindeutig ohne Beachtung der Groß-/Kleinschreibung je Ziel; Verstoß wirft `ArgumentException`. Eingebaute Profile lassen sich nicht überschreiben, umbenennen oder löschen (`InvalidOperationException`). Dateien: `settings.json`, `profiles.json`. Schreiben über Temp-Datei und `File.Replace`/`Move`.

- [ ] **Step 1: Tests schreiben**
```csharp
// SettingsStoreTests
[Fact] void Missing_file_gives_defaults()               // StartWithWindows true, TrustLinkReport false, Guard 50
[Fact] void Roundtrips_all_fields()
[Fact] void Corrupt_file_gives_defaults_and_keeps_bad_copy()   // Inhalt "{ \"Start" -> Defaults, settings.json.bad existiert
[Fact] void Empty_file_gives_defaults()
[Fact] void Out_of_range_values_are_clamped()           // Guard 0 -> 5, 500 -> 100, SidetoneLevel 7 -> 1
// ProfileStoreTests
[Fact] void Has_builtin_profiles_per_target()
[Fact] void Neutral_is_all_zero()
[Fact] void Save_and_reload_custom_profile()
[Fact] void Builtin_cannot_be_deleted_renamed_or_overwritten()
[Fact] void Duplicate_name_differs_only_in_case_is_rejected()
[Theory] void Invalid_names_rejected(...)               // "", "   ", 41 Zeichen
[Fact] void Unknown_profile_name_falls_back_to_Neutral()
[Fact] void Corrupt_profiles_file_keeps_builtins_and_bad_copy()
[Fact] void Normalized_clamps_and_pads()                // 3 Gains {20,-20,1} -> 10 Werte {12,-12,1,0…}
```
- [ ] **Step 2:** Run. Expected: FAIL. **Step 3:** Umsetzen. **Step 4:** Run. Expected: PASS. **Step 5:** Commit „settings and profile stores".

### Task 6: EQ-Datei erzeugen

**Files:** Create: `Core/Equalizer/EqConfigWriter.cs`. Test: `EqConfigWriterTests.cs`

**Interfaces:** Consumes: `EqProfile`. Produces:
```csharp
public sealed record EqSide(string? EndpointGuid, bool Enabled, EqProfile Profile);
public static class EqConfigWriter { public static string Build(EqSide output, EqSide mic); }
```
Ausgabeformat (Zeilenende `\r\n`, invariante Kultur, Werte auf zwei Nachkommastellen gerundet und ohne überflüssige Nullen):
```
# MMX 200 Companion - generated file, changes will be overwritten
Device: {03974355-2716-4cb8-9290-1a61678792d3}
Preamp: -3 dB
Filter 1: ON PK Fc 31 Hz Gain 2.5 dB Q 1.41
…
Device: {82b1f11e-6a46-44bf-b0a9-4649a0b67b07}
…
```
Regeln: Eine Seite ohne `EndpointGuid` oder mit `Enabled == false` erzeugt keinen Block. Bänder mit 0 dB werden ausgelassen, die Nummerierung der übrigen läuft lückenlos ab 1. `Preamp` wird bei 0 dB ausgelassen. Ein Block, der dadurch leer wäre, entfällt ganz. Sind beide Seiten leer, bleibt nur die Kopfzeile.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Both_sides_disabled_gives_header_only()
[Fact] void Output_block_has_device_preamp_and_filters()        // exakter Textvergleich für ein Profil mit 2 Bändern
[Fact] void Zero_gain_bands_are_skipped_and_numbering_is_dense()
[Fact] void Zero_preamp_is_omitted()
[Fact] void All_zero_enabled_profile_emits_no_block()
[Fact] void Missing_guid_emits_no_block()
[Fact] void Uses_dot_decimal_under_german_culture()             // CurrentCulture de-DE, Gain 2.5 -> "2.5 dB", kein ","
[Fact] void Output_block_comes_before_mic_block()
[Fact] void Uses_crlf_line_endings()
```
- [ ] **Step 2:** Run. Expected: FAIL. **Step 3:** Umsetzen. **Step 4:** Run. Expected: PASS. **Step 5:** Commit „eq config writer".

### Task 7: Equalizer APO einbinden

**Files:** Create: `Core/Equalizer/ConfigTxtEditor.cs`, `IApoLocator.cs`, `EqualizerService.cs`, `Windows/Equalizer/RegistryApoLocator.cs`. Test: `ConfigTxtEditorTests.cs`, `EqualizerServiceTests.cs`, Fixture `tests/…/Fixtures/config-default.txt`

**Interfaces:** Consumes: `EqConfigWriter`, `EqSide`. Produces:
```csharp
public static class ConfigTxtEditor {
    public const string IncludeLine = "Include: mmx200-companion.txt";
    public static string EnsureIncludeFirst(string content);      // idempotent
    public static bool IsFactoryDefault(string content);
    public static string DisableFactoryDefaults(string content);  // stellt "# " vor die aktiven Standardzeilen
}
public sealed record ApoStatus(bool Installed, string? ConfigDir, bool OutputEnabled, bool MicEnabled);
public interface IApoLocator { ApoStatus Detect(string? outputGuid, string? micGuid); }
public sealed class EqualizerService {
    public EqualizerService(IApoLocator locator);
    public const string FileName = "mmx200-companion.txt", BackupName = "config.txt.mmx200-backup";
    public ApoStatus Status { get; }
    public void Refresh(string? outputGuid, string? micGuid);
    public void Apply(EqSide output, EqSide mic);                 // ohne Installation: tut nichts
}
```
Regeln für `EnsureIncludeFirst`: Steht die Zeile schon als erste aktive Zeile, bleibt der Inhalt unverändert. Sonst werden alle vorhandenen Vorkommen entfernt und die Zeile als erste Zeile eingefügt. BOM, Zeilenende-Stil (`\r\n` oder `\n`) und fehlender Zeilenumbruch am Dateiende bleiben erhalten; alle anderen Zeilen bleiben unverändert. Vergleich der Zeile ohne Beachtung von Groß-/Kleinschreibung und Randleerzeichen; auskommentierte Vorkommen zählen nicht.

`IsFactoryDefault`: wahr, wenn die aktiven Zeilen (ohne Leerzeilen, Kommentare und unsere Include-Zeile) genau denen der Fixture `config-default.txt` entsprechen.

`Apply`: schreibt `mmx200-companion.txt` über Temp-Datei; beim ersten Mal legt es `config.txt.mmx200-backup` an (nie überschreiben), ruft bei Auslieferungszustand `DisableFactoryDefaults` und immer `EnsureIncludeFirst` auf. `config.txt` wird nur geschrieben, wenn sich der Inhalt ändert. E/A-Fehler werden protokolliert und als `Status` sichtbar, nicht geworfen.

- [ ] **Step 1: Checkpoint mit dem Nutzer.** Equalizer APO wird vom Nutzer installiert (Adminrechte, schaltet `DisableProtectedAudioDG=1`; dem hat der Nutzer zugestimmt). Im Configurator beide Geräte „beyerdynamic LL Adapter" (Wiedergabe und Aufnahme) anhaken, bei Aufforderung neu starten.
- [ ] **Step 2:** Die frisch installierte `config.txt` unverändert als `Fixtures/config-default.txt` ins Repository kopieren.
- [ ] **Step 3: Tests schreiben**
```csharp
// ConfigTxtEditorTests
[Fact] void Adds_include_as_first_line()
[Fact] void Is_idempotent()                                   // zweimal anwenden == einmal
[Fact] void Moves_include_from_below_to_top()                 // genau ein Vorkommen, an erster Stelle
[Fact] void Preserves_bom_crlf_and_missing_final_newline()    // drei Fälle, Rest Byte für Byte gleich
[Fact] void Preserves_lf_only_files()
[Fact] void Commented_include_does_not_count()                // "# Include: mmx200-companion.txt" -> Zeile wird ergänzt
[Fact] void Empty_file_becomes_single_include_line()
[Fact] void Fixture_is_factory_default()
[Fact] void Modified_config_is_not_factory_default()          // Fixture + "Filter 1: ON PK Fc 100 Hz Gain 3 dB Q 1"
[Fact] void DisableFactoryDefaults_comments_all_active_lines_of_fixture()
// EqualizerServiceTests (temporärer Ordner, IApoLocator als Attrappe)
[Fact] void Apply_without_installation_writes_nothing()
[Fact] void First_apply_creates_backup_include_and_eq_file()
[Fact] void Backup_is_not_overwritten_on_second_apply()
[Fact] void Modified_config_keeps_foreign_lines()             // fremde Filterzeile bleibt aktiv
[Fact] void Config_txt_not_rewritten_when_unchanged()         // Änderungszeit bleibt gleich
[Fact] void Readonly_config_dir_does_not_throw()
```
- [ ] **Step 4:** Run. Expected: FAIL. **Step 5:** Umsetzen.
- [ ] **Step 6:** `RegistryApoLocator`: `ConfigPath` aus `HKLM\SOFTWARE\EqualizerAPO` (64-Bit-Ansicht) lesen. Ob Equalizer APO für einen Endpunkt aktiviert ist, steht in dessen `FxProperties` unter `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\{Render|Capture}\{guid}`: Vor dem Schreiben am Zielrechner die Werte eines aktivierten und eines nicht aktivierten Endpunkts vergleichen und die Erkennung auf die CLSID stützen, die Equalizer APO dort einträgt. Ergebnis im Code kommentieren.
- [ ] **Step 7:** Run `dotnet test`. Expected: PASS.
- [ ] **Step 8: Handprüfung.** Mit einem kleinen Aufruf `Apply` für die Ausgabe mit +12 dB bei 62 Hz ausführen. Expected: Bass hörbar angehoben, Änderung ohne Neustart; `config.txt` beginnt mit der Include-Zeile. Bestätigt die Prüfung nicht, dass `Device: {guid}` greift, auf `Device: beyerdynamic LL Adapter` plus `Stage: post-mix` bzw. `Stage: capture` umstellen und die Tests aus Task 6 anpassen.
- [ ] **Step 9:** Commit „equalizer apo integration".

### Task 8: Audio-Endpunkte, Lautstärke, Lautstärke-Schutz

**Files:** Create: `Core/Audio/IAudioEndpoints.cs`, `IVolumeControl.cs`, `VolumeGuard.cs`, `Windows/Audio/DongleAudioEndpoints.cs`, `EndpointVolumeControl.cs`. Test: `VolumeGuardTests.cs`

**Interfaces:** Produces:
```csharp
public sealed record EndpointInfo(string Id, string Guid, string Name);   // Guid in der Form "{…}" kleingeschrieben
public interface IVolumeControl { float Level { get; set; } bool Muted { get; set; } event Action? Changed; }
public interface IAudioEndpoints : IDisposable {
    EndpointInfo? Output { get; }  EndpointInfo? Mic { get; }
    IVolumeControl? OutputVolume { get; }  IVolumeControl? MicVolume { get; }
    event Action? EndpointsChanged;
}
public static class VolumeGuard { public static bool Apply(IVolumeControl? output, AppSettings settings); } // true, wenn gesenkt
```
Festlegungen: Endpunkte des Dongles werden daran erkannt, dass die Eigenschaft `{b3f8fa53-0004-438e-9003-51a46e139bfc},2` des Endpunkts `VID_2E50&PID_002F` enthält (ohne Beachtung der Groß-/Kleinschreibung). `EndpointsChanged` über `IMMNotificationClient`. `Changed` der Lautstärke über `AudioEndpointVolume.OnVolumeNotification`. Ereignisse kommen auf fremden Threads.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Disabled_guard_does_nothing()
[Fact] void Lowers_level_above_limit()        // Level 1.0, Limit 50 -> 0.5, Rückgabe true
[Fact] void Leaves_level_at_or_below_limit()  // 0.5 und 0.2 bleiben, Rückgabe false
[Fact] void Null_output_is_tolerated()
```
- [ ] **Step 2:** Run. Expected: FAIL. **Step 3:** `VolumeGuard` und die Windows-Klassen umsetzen. **Step 4:** Run. Expected: PASS.
- [ ] **Step 5: Handprüfung.** In `tools/HidDump` die gefundenen Endpunkte mit Name, Guid und Lautstärke ausgeben. Expected: genau „Lautsprecher (beyerdynamic LL Adapter)" und „Mikrofon (beyerdynamic LL Adapter)"; Verstellen des Windows-Reglers erzeugt eine neue Ausgabezeile.
- [ ] **Step 6:** Commit „audio endpoints and volume".

### Task 9: Mithören

**Files:** Create: `Core/Audio/ISidetone.cs`, `SidetoneController.cs`, `Windows/Audio/WasapiSidetone.cs`. Test: `SidetoneControllerTests.cs`

**Interfaces:** Consumes: `LinkState`, `AppSettings`. Produces:
```csharp
public interface ISidetone : IDisposable { bool Running { get; } float Level { get; set; } void Start(); void Stop(); }
public sealed class SidetoneController {
    public SidetoneController(ISidetone sidetone);
    public bool Enabled { get; }
    public bool Enable(bool noticeAlreadyShown);   // Rückgabe: Verzögerungs-Hinweis jetzt zeigen
    public void Disable();
    public void OnLinkState(LinkState state);      // Disconnected oder DongleMissing -> stoppt und Enabled = false
    public void OnEndpointsChanged(bool bothPresent);
}
```
`WasapiSidetone`: `WasapiCapture` (shared, ereignisgesteuert) vom Mikrofon-Endpunkt in einen `BufferedWaveProvider` mit 100 ms Puffer und `DiscardOnBufferOverflow`, Pegel über `VolumeSampleProvider`, Ausgabe über `WasapiOut` (shared, ereignisgesteuert) auf den Ausgabe-Endpunkt. Unterschiedliche Formate werden auf das Ausgabeformat umgerechnet (Mono auf Stereo, Abtastrate). `Start` bei fehlendem Endpunkt tut nichts. Fehler im Betrieb stoppen das Mithören und werden protokolliert.

- [ ] **Step 1: Tests schreiben**
```csharp
[Fact] void Enable_starts_and_requests_notice_first_time()     // Enable(false) -> true, Running
[Fact] void Enable_does_not_request_notice_again()             // Enable(true) -> false
[Theory] void Link_loss_stops_and_disables(LinkState s)        // Disconnected, DongleMissing
[Fact] void Unknown_and_Connected_keep_running()
[Fact] void Missing_endpoint_stops_and_disables()
[Fact] void Disable_stops()
```
- [ ] **Step 2:** Run. Expected: FAIL. **Step 3:** Umsetzen. **Step 4:** Run. Expected: PASS.
- [ ] **Step 5: Handprüfung** über einen Schalter in `tools/HidDump`: eigene Stimme im Headset hörbar, Pegel 0 ist stumm, Abziehen des Dongles beendet ohne Absturz. Gemessene Verzögerung im Commit-Text notieren.
- [ ] **Step 6:** Commit „sidetone".

### Task 10: ViewModels

**Files:** Create: die vier Dateien unter `Core/ViewModels/`, `Core/Settings/IAutostart.cs`. Test: `MainViewModelTests.cs`, `EqualizerViewModelTests.cs`, `DiagnosticViewModelTests.cs`, `SettingsViewModelTests.cs`

**Interfaces:** Consumes: alles aus Task 2 bis 9. Produces:
```csharp
public interface IAutostart { bool Enabled { get; set; } }
public interface IUiDispatcher { void Post(Action action); }   // Tests: führt sofort aus
public sealed class MainViewModel : INotifyPropertyChanged {
    public MainViewModel(IDongleMonitor, IAudioEndpoints, ISidetone, EqualizerService, ProfileStore,
                         SettingsStore, IAutostart, IUiDispatcher);
    public LinkState Link { get; }
    public bool AudioAvailable { get; }            // beide Endpunkte vorhanden
    public double OutputVolume { get; set; }  public bool OutputMuted { get; set; }    // 0…100
    public double MicVolume { get; set; }     public bool MicMuted { get; set; }
    public bool SidetoneEnabled { get; set; } public double SidetoneLevel { get; set; }
    public bool ShowSidetoneNotice { get; }        // einmalig nach erstem Einschalten
    public bool EqAvailable { get; }               // APO installiert und für die Seite aktiviert
    public bool OutputEqEnabled { get; set; } public string OutputProfile { get; set; }
    public bool MicEqEnabled { get; set; }    public string MicProfile { get; set; }
    public EqualizerViewModel Equalizer { get; } public DiagnosticViewModel Diagnostics { get; }
    public SettingsViewModel Settings { get; }
    public void Start();
}
```
`EqualizerViewModel`: je Ziel aktuelles Profil als bearbeitbare Bänder; jede Änderung ruft nach 150 ms Ruhe `EqualizerService.Apply`; Speichern, Umbenennen, Löschen, Zurücksetzen über `ProfileStore`. `DiagnosticViewModel`: `Entries`, `NoteText`, `AddNoteCommand`, `ExportText()`, `ClearCommand`. `SettingsViewModel`: `StartWithWindows` (schreibt `IAutostart`), `VolumeGuardEnabled`, `VolumeGuardPercent`, `TrustLinkReport`. Jede Änderung speichert über `SettingsStore`.

Regeln: Wechsel auf `Connected` (oder, ohne vertrauten Statusbericht, das Einstecken des Dongles) ruft `VolumeGuard.Apply`. Fehlen die Endpunkte, ist `AudioAvailable` falsch und die Setter tun nichts.

- [ ] **Step 1: Tests schreiben** (alle Abhängigkeiten als Attrappen)
```csharp
[Fact] void External_volume_change_updates_property()            // Attrappe feuert Changed -> PropertyChanged("OutputVolume")
[Fact] void Setting_volume_writes_endpoint()                     // 68 -> Level 0.68f
[Fact] void No_endpoints_means_audio_unavailable_and_setters_noop()
[Fact] void Link_follows_tracker()                               // Präsenz true -> Unknown
[Fact] void Trusted_status_report_gives_Connected()
[Fact] void Guard_applies_on_connect_when_enabled()
[Fact] void Guard_applies_on_dongle_plug_when_report_untrusted()
[Fact] void Sidetone_notice_shown_once_and_persisted()
[Fact] void Eq_unavailable_without_apo()
[Fact] void Selecting_profile_applies_and_persists()
[Fact] void Eq_toggle_off_applies_empty_side()
[Fact] void Band_change_applies_after_debounce()                 // EqualizerViewModel
[Fact] void Reset_restores_stored_profile()
[Fact] void Add_note_appends_entry_and_clears_text()             // DiagnosticViewModel
[Fact] void Autostart_setting_writes_IAutostart()                // SettingsViewModel
```
- [ ] **Step 2:** Run. Expected: FAIL. **Step 3:** Umsetzen. **Step 4:** Run. Expected: PASS. **Step 5:** Commit „view models".

### Task 11: App-Hülle, Fenster und erster Gerätetest

**Files:** Create: alles unter `src/Mmx200Companion.App/`, `Windows/Settings/RunKeyAutostart.cs`, `Windows/FileLogger.cs`

**Interfaces:** Consumes: `MainViewModel` und die Windows-Implementierungen.

Festlegungen:
- Eine Instanz (benannter Mutex `Mmx200Companion`); ein zweiter Start beendet sich still.
- Tray-Symbol in vier Zuständen: Dongle fehlt (grau mit Warnzeichen), unbekannt (grau), verbunden (farbig), getrennt (grau durchgestrichen). Tooltip nennt den Zustand.
- Linksklick öffnet das Flyout über dem Infobereich, Klick außerhalb schließt es. Aufbau wie in der Skizze der Spec. Rechtsklick: Stumm, EQ an/aus, Einstellungen, Beenden.
- Fenster „Equalizer" (zwei Reiter, je An/Aus, Vorverstärkung, 10 Regler, Profilauswahl, Speichern, Umbenennen, Löschen, Zurücksetzen), „Diagnose" (Liste, Notizfeld, Speichern unter…, Leeren) und „Einstellungen". Ist `EqAvailable` falsch, zeigen die EQ-Bereiche statt der Regler die Einrichtungsschritte für Equalizer APO.
- Autostart: Wert `Mmx200Companion` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- `FileLogger`: eine Datei je Tag, die letzten 7 bleiben.
- Info-Text: „Inoffizielle Software. Nicht von beyerdynamic."
- Unbehandelte Ausnahmen werden protokolliert; die App läuft weiter, wo das möglich ist.

- [ ] **Step 1:** Umsetzen. Run: `dotnet build`. Expected: 0 Warnungen, 0 Fehler. `dotnet test`: PASS.
- [ ] **Step 2: Handprüfung.** App starten: Symbol erscheint, Flyout zeigt beide Lautstärken, Windows-Regler und App bleiben in beide Richtungen synchron, Mithören schaltbar, EQ-Profilwechsel hörbar, zweiter Start erzeugt kein zweites Symbol, Dongle abziehen und einstecken wechselt das Symbol.
- [ ] **Step 3: Checkpoint mit dem Nutzer (Verbindungsstatus).** Diagnose-Fenster öffnen, Headset aus- und einschalten, Mikrofon stummschalten, Lautstärkerad drehen, Augmented Mode schalten, Ladekabel anstecken; je Aktion eine Notiz setzen und den Mitschnitt unter `docs/captures/` speichern. Auswerten: Kommt `55 xx 00/01` auf `FF90` passend zum Ein- und Ausschalten, wird in den Einstellungen `TrustLinkReport` eingeschaltet und der Standardwert in `AppSettings` auf `true` gesetzt (Test anpassen). Verstellt das Rad die Windows-Lautstärke? Ergebnis beider Fragen in die Spec unter „Gegebenheiten" eintragen.
- [ ] **Step 4:** Commit „app shell and windows".

### Task 12: Auslieferung

**Files:** Create: `README.md`, `build.ps1`

- [ ] **Step 1:** `build.ps1`: `dotnet publish src/Mmx200Companion.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist`.
- [ ] **Step 2:** Run `./build.ps1`. Expected: `dist/Mmx200Companion.exe` vorhanden und startet auf dem Zielrechner.
- [ ] **Step 3:** `README.md`: was die App kann und nicht kann, Einrichtung von Equalizer APO, Hinweis „inoffiziell", Speicherorte, wie man den EQ ganz entfernt (Include-Zeile löschen, Sicherungskopie zurückspielen).
- [ ] **Step 4:** Gesamtlauf `dotnet test`: PASS. Commit „publish script and readme".
