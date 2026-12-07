# Gamer Control Panel (Oyuncu Kontrol Paneli)

A lightweight Windows companion app for gamers: per-game profiles, display adjustments,
crosshair and performance overlays, a reversible "Best Mode", and graphics setting tips.

**Rule #1: zero FPS cost.** The app sits in the tray while you play, runs at Below Normal
priority with Windows 11 efficiency mode (EcoQoS), polls nothing when idle, and gives its memory
back to Windows (about 3 MB in Task Manager while in the tray). Its window is drawn by the CPU,
not the GPU: it never shares the graphics card with your game (and uses ~45 MB instead of ~190 MB
while open).

> Status: **stage 4 of 8** (profiles, tray, TR/EN UI, game detection, display adjustments,
> crosshair). See the roadmap.

## Crosshair

- A separate, always-on-top, click-through window that never takes focus (no injection). It
  is drawn once when a setting changes (pure C# anti-aliased rasterizer) and then costs nothing.
- A game profile's crosshair shows only while that game is in front, at the center of the
  game's window; Alt+Tab to another app hides it. Never on the desktop.
- **Ctrl+Alt+F10** (changeable) hides and shows it; "Show on screen for 5 s" tests it without a
  game. The settings preview uses real screen pixels, so it matches the game at any Windows
  display scaling.
- Shows in borderless and windowed games, not in exclusive fullscreen.

## Display adjustments

- **Brightness, contrast, gamma, night mode:** the display's gamma ramp (a lookup table the GPU
  applies on the way to the monitor). No FPS cost, nothing touches the game, works in every
  mode. Applied on top of the display's own calibration. If Windows refuses a strong curve, the
  strongest accepted version is used and the UI says so. Does not work while HDR is on.
- **Saturation and color-blindness filters:** a full-screen color matrix through the Windows
  Magnification API (like Windows' own color filters). Visible in borderless/windowed games,
  not in exclusive fullscreen. Filters use daltonization (Machado et al. 2009 simulation +
  Fidaner et al. error shift).
- **The desktop is never changed.** A game's profile is applied when the game starts and fully
  undone when it closes. While editing a game profile's Display tab, the change is previewed
  live and undone when you leave the tab.
- Game not recognized? Start it, come back to the Games page: the last program that was in
  front is shown and can be added as a game in one click.
- **Ctrl+Alt+F9** (changeable in Settings) turns everything off and on, also in games.
- The original gamma ramp is saved in the restore journal before any change; after a crash or
  power loss, the next start puts the screen back.

## Safety principles

- No code injection, no hooks into games, no DLLs in game processes. Overlays are separate,
  click-through windows.
- No macros or input automation. Global hotkeys use `RegisterHotKey`, not keyboard hooks.
- Game detection never opens a game's process: it uses Windows' foreground-window
  notification and the process list (the same list Task Manager shows). While a game runs, one
  check every 2 seconds sees whether its window still exists; with no game, nothing runs.
- Games with anti-cheat are never touched: no process access, no file writes, no priority
  changes.
- Every system change is written to a restore journal *before* it is made and is reverted when
  the game closes, on exit, or on the next start after a crash.
- Runs as a normal user. Features that need administrator rights say so and ask only when
  turned on.

## Download (players)

1. Open this repository's **Releases** page and download `GamerControlPanel-Setup-vX.Y.Z.exe`
   (about 2 MB).
2. Double-click it and follow the wizard (Turkish or English). No administrator rights needed.
   If the PC does not have the .NET 10 Desktop Runtime yet, setup downloads it from Microsoft
   (about 57 MB, once); only that step asks for administrator permission.
3. Start it from the Start menu. Uninstall it from Windows Settings → Apps like any other app.

Windows may show "Windows protected your PC" (SmartScreen) because the app is new and not
code-signed yet: click **More info → Run anyway**.

No-install option: `GamerControlPanel-vX.Y.Z-portable.exe` (0.5 MB). It needs the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0); if that is missing,
Windows shows a download link when you start it.

## Build from source (developers)

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Building the
installer also needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)
(`winget install JRSoftware.InnoSetup`).

```powershell
dotnet build
dotnet test
dotnet run --project src/GamerControlPanel.App
```

Build the release files (what gets uploaded to GitHub Releases) into `artifacts\release`:

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

> Keep the repository in a short path (for example `C:\src\GamerControlPanel`). MSBuild cannot
> copy files whose full path is longer than 260 characters unless Windows long paths are enabled.

Useful command-line options:

| Option | Effect |
|---|---|
| `--tray` | Start hidden in the tray (used by "Start with Windows") |
| `--exit` | Ask the running copy to quit cleanly and wait for it (used by setup and uninstall) |
| `--data-dir <path>` | Store data in another folder (portable use, testing) |
| `--smoke-test <dir>` | Open every page in every language, save screenshots, exit 0 on success |

## Project layout

```
src/GamerControlPanel.Core    UI-independent logic: models, storage, restore journal,
                              localization, process tuning, crosshair geometry
src/GamerControlPanel.App     WPF (MVVM) UI, tray icon, dark theme, language files
tests/GamerControlPanel.Core.Tests
installer/GamerControlPanel.iss   Inno Setup installer script
tools/publish.ps1             Builds the release files (setup + portable exe)
tools/make-icon.ps1           Regenerates the app icon
```

User data lives in `%APPDATA%\GamerControlPanel\`:
`settings.json`, `profiles/*.json`, `backups/`, `logs/`, `restore-journal.json`.

## Game list

The built-in list is [`src/GamerControlPanel.App/Data/games.json`](src/GamerControlPanel.App/Data/games.json)
(Roblox, PUBG, League of Legends, Valorant, CS2, Fortnite, GTA V, Minecraft, Apex Legends,
Dota 2), with its source and review date. Entries with `"confidence": "low"` have an exe name
that still needs confirming on a real install. To update the list without a new build, put a
`games.json` in a `Data` folder next to `GamerControlPanel.exe`. Users add their own games on the
Games page (stored in `%APPDATA%\GamerControlPanel\custom-games.json`).

`dotnet test` skips the tests that touch the real desktop; run them with
`$env:GCP_INTEGRATION=1` (they open Character Map for a moment and change the screen gamma and
colors for half a second, then restore them).

## Adding a language

Copy `src/GamerControlPanel.App/Languages/en.json` to `<code>.json` (for example `de.json`),
set `code`, `name` and `englishName`, and translate the values. The language appears in
Settings automatically. `dotnet test` fails if a key is missing or extra.

Built-in languages are embedded in the exe. To try a translation without building, put the file
in a `Languages` folder next to `GamerControlPanel.exe`; it is loaded on start.

## Roadmap

1. ✅ Skeleton and profile system
2. ✅ Game list and detection (built-in list + custom games)
3. ✅ Brightness / gamma / color filters
4. ✅ Crosshair overlay
5. FPS and temperature overlay
6. Game mode and FPS boost (safe, reversible)
7. Per-game graphics recommendations
8. Performance overhead test and optimization

---

## Türkçe özet

Oyuncular için hafif bir Windows yardımcı uygulaması. En önemli kural: **sıfır FPS kaybı**.
Oyun sırasında uygulama tepside bekler, BelowNormal öncelikte ve verimlilik modunda çalışır,
boştayken hiçbir şeyi yoklamaz.

- **İndirmek için:** Releases sayfasından `GamerControlPanel-Setup-vX.Y.Z.exe` dosyasını
  (yaklaşık 2 MB) indir, çift tıkla, kurulumu tamamla. Bilgisayarda .NET 10 yoksa kurulum onu
  Microsoft'tan bir kez indirir. SmartScreen uyarısı çıkarsa: **Ek bilgi → Yine de çalıştır**.
- **Geliştirmek için:** .NET 10 SDK. `dotnet build`, `dotnet test`,
  `dotnet run --project src/GamerControlPanel.App`. Release dosyaları: `tools\publish.ps1`.
- Arayüz Türkçe ve İngilizce. Yeni dil eklemek için `Languages/en.json` dosyasını kopyalayıp
  çevirmek yeterli.
