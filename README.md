<div align="center">

<img src="docs/images/logo.png" width="96" alt="Gamer Control Panel" />

# Gamer Control Panel

**English** · [Türkçe](README.tr.md) · Windows 10 / 11

A lightweight companion app for PC gamers: per-game profiles, crosshair, FPS and temperature
overlay, one-click "Best Mode", per-game graphics tips and play history.<br/>
**Rule #1: zero FPS loss.**

[![Latest release](https://img.shields.io/github/v/release/DeadWolf1481/GamerControlPanel?label=release&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/DeadWolf1481/GamerControlPanel/total?label=downloads&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-2ea44f)](LICENSE)
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6)

### [⬇️ Download (installer, 4 MB)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)

[Install](#install-2-minutes) · [Screenshots](#screenshots) · [Features](#features) ·
[Can it get me banned?](#can-it-get-me-banned) · [FAQ](#faq) · [How it works](#how-it-works) ·
[Build from source](#build-from-source)

</div>

## Install (2 minutes)

1. **[Open the latest release](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)**
   and click `GamerControlPanel-Setup-v….exe` under **Assets** (about 4 MB).
2. Double-click the file and finish the setup. No administrator rights needed.
   - If the PC does not have the .NET 10 Desktop Runtime yet, setup downloads it from Microsoft
     once (about 57 MB). Windows asks for permission only for this step.
3. If **"Windows protected your PC"** appears, click **More info → Run anyway**. It appears
   because the app is new and not code-signed yet.
4. Open **Gamer Control Panel** from the Start menu. It recognizes supported games by itself when
   you start them, and waits in the system tray (next to the clock) while you play.

The app starts in English. To change the language: **Settings → Language** (English, Türkçe, or
the same as Windows).

> **No install:** download `GamerControlPanel-v…-portable.exe` from the same page and run it. It
> needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0); if that
> is missing, Windows shows a download link.
>
> **Uninstall:** Windows Settings → Apps → Gamer Control Panel → Uninstall. Everything the app
> changed is undone when it closes.

## Screenshots

| Dashboard and play history | Game Mode ("Best Mode") |
|---|---|
| ![Dashboard](docs/images/dashboard.png) | ![Game Mode](docs/images/game-mode.png) |
| **Graphics tips** | **Performance test** |
| ![Graphics tips](docs/images/graphics.png) | ![Performance test](docs/images/performance-test.png) |
| **Crosshair, hidden while scoped in** | **Sensitivity converter** |
| ![Crosshair settings](docs/images/crosshair.png) | ![Sensitivity converter](docs/images/sensitivity.png) |

## Features

<img src="docs/images/overlay.png" align="right" width="200" alt="Performance overlay" />

- **FPS and temperature overlay:** FPS, CPU/GPU usage, GPU temperature, RAM and the app's own load
  in a corner of the game. **Ctrl+Alt+F11** turns it on and off. FPS permission and CPU
  temperature are entirely your choice.
- **Crosshair:** a separate, click-through window in the middle of the game. Nothing is added to
  the game. **Ctrl+Alt+F10** turns it on and off. It can hide by itself while you are scoped in:
  choose the scope key (right click, left click or any other key) and "hold" or "press once" in
  the game's profile.
- **Best Mode:** one click sets the power mode to "Best performance", lowers the priority of the
  background apps you choose (or closes them) and, if you want, cleans temporary files. Every
  change is saved first and undone when you turn it off. A game profile can turn it on by itself.
- **Graphics tips:** for 51 games, what to choose in the game's own settings menu, and why. They
  follow your preference (FPS first / Balanced / Quality first) and how strong your PC is. Games
  not on the list get general tips; you can write down the values you chose, add your own rows, and
  add your last session (FPS, temperature, time) to your notes with one click.
- **Game profiles:** a separate crosshair, overlay, display setting and Best Mode for each game.
  Applied when the game starts, undone when it closes.
- **Display adjustments:** brightness, contrast, gamma, night mode, saturation and color-blindness
  filters. Your desktop never changes; they apply only while the game is open. **Ctrl+Alt+F9**
  turns them all off and on.
- **Resolution (4:3 stretched):** before a game, pick any resolution your monitor lists (16:9,
  16:10, 4:3, 5:4...), stretched or with black bars. Your desktop comes back when the game closes,
  and optionally while you are Alt+Tabbed out. It is the same as changing the resolution in
  Windows' display settings: the game and its files are not touched. Each game's profile can also
  have its own resolution (Profiles → Resolution tab).
- **One-click Play:** games installed with Steam, Epic Games, Riot Client and Ubisoft Connect are
  found by themselves (only the store's own list is read). Play prepares the game's profile first
  (so the game opens in the profile's resolution), then starts the game the same way as the
  store's own Play button. For Battle.net, the EA app and others, pick the game's shortcut once.
- **Sensitivity converter:** converts your mouse sensitivity from one game to another (such as
  CS2 → VALORANT; 12 games), and shows the value in every game, the distance for a full turn
  (cm/360) and eDPI. Arithmetic only: you type the value into the game yourself.
- **Play history:** how long the last game was open and in front, average FPS, highest GPU/CPU
  temperature, play time today and in the last 7 days, most played games.
- **Performance test:** measures the app's own processor and memory load and rates it "very
  light / light / higher than expected".
- **English and Turkish** interface.

**Built-in games (51):** the most played ones on Steam, Epic and their own launchers.

- **Competitive / shooter:** Counter-Strike 2, VALORANT, Fortnite, PUBG: Battlegrounds, Apex Legends,
  Call of Duty, Overwatch, Rainbow Six Siege X, Marvel Rivals, THE FINALS, Battlefield 6,
  ARC Raiders, Escape from Tarkov, Delta Force, Arena Breakout: Infinite, Hunt: Showdown 1896,
  Deadlock, Team Fortress 2, War Thunder
- **MOBA / sports / racing:** League of Legends, Dota 2, Rocket League, EA SPORTS FC, Forza Horizon 6
- **Action / co-op:** HELLDIVERS 2, Destiny 2, Warframe, NARAKA: BLADEPOINT, Dead by Daylight,
  Fall Guys
- **Open world / RPG:** GTA V, Red Dead Redemption 2, Cyberpunk 2077, ELDEN RING, Baldur's Gate 3,
  The Witcher 3, Monster Hunter Wilds, Path of Exile 2, Phantom Blade Zero, AION 2
- **Gacha:** Genshin Impact, Honkai: Star Rail, Zenless Zone Zero, Wuthering Waves
- **Survival / simulation:** Minecraft, Roblox, Rust, Palworld, Valheim, DayZ,
  Euro Truck Simulator 2

Any other game can be added from the Games page with one click.

## Can it get me banned?

The app does nothing that an anti-cheat should have a problem with:

- It adds no code, hook or DLL to the game. The crosshair and overlay are separate windows.
- There are no macros and no key automation. If "hide while scoped in" is on, the app only looks
  at whether the key you chose is down while the game is in front: no key is sent, blocked or
  recorded.
- It never touches games with anti-cheat: no access to the game's process, no priority change,
  nothing written to its files.
- It writes to no game's settings files. Graphics tips are only shown; you change the settings in
  the game yourself.
- The Resolution page only changes Windows' display setting for a while (the same as doing it in
  Windows' settings or the graphics card's panel). No anti-cheat has said that it forbids this and
  there is no known ban for it. Stretching is never done by editing a game's settings file.
- "Play" opens the game with Steam's, Epic Games', Riot Client's or Ubisoft Connect's own link (or
  the shortcut you chose), the same as starting it from the store. To find installed games, only
  the store's own list and the file names in the folder are read; no file is opened.
- The sensitivity converter only calculates; it does not touch the game or its settings.
- It installs no driver. The PawnIO driver needed for CPU temperature is off by default; some
  anti-cheats (such as FACEIT) may refuse to start while it is loaded, and the app says so.

Some competitive platforms and tournaments do not allow crosshair overlays: check the rules of the
game you play. Game companies can also change their rules over time. If you see an anti-cheat
warning, turn that feature off and open an
[issue](https://github.com/DeadWolf1481/GamerControlPanel/issues).

## FAQ

**The overlay shows "—" instead of FPS.**
Windows gives FPS data only to administrators and the "Performance Log Users" group. Go to
Settings → FPS permission → **Give permission once**, then sign out of Windows and in again. FPS
cannot be shown in OpenGL games and some Vulkan games.

**The crosshair or overlay does not show in the game.**
Run the game in **Borderless** or **Windowed** mode. Separate windows cannot show over a game in
exclusive fullscreen.

**My game is not on the list.**
Open the game, then go back to the app's Games page: the last open program can be added as a game
with one click. The Graphics Tips page gives general tips for your PC, and you can add your own
settings.

**CPU temperature is missing.**
It is off by default. It needs the PawnIO driver and administrator rights; Settings explains it
step by step.

**How do I play 4:3 stretched?**
On the Resolution page click a 4:3 resolution (such as 1280×960), choose "Keep", then start the
game. If the game is in "Fullscreen" mode, choose the same resolution in the game too. VALORANT
and Overwatch 2 show black bars at 4:3 instead of stretching. On some laptops (when the integrated
graphics drives the screen) the graphics card may not stretch; then set scaling to "Full screen"
in the graphics card's panel.

**Does the app lower my FPS?**
While you play it waits in the tray with low priority and in efficiency mode (about 3 MB of
memory). You can measure it on your own PC on the Performance Test page.

**Is my data sent anywhere?**
No. Settings, profiles and play history stay in `%APPDATA%\GamerControlPanel` on your PC.

## How it works

**Zero FPS cost.** The app sits in the tray while you play, runs at Below Normal priority with
Windows 11 efficiency mode (EcoQoS), polls nothing when idle, and gives its memory back to Windows
(about 3 MB in Task Manager while in the tray). Its window is drawn by the CPU, not the GPU: it
never shares the graphics card with your game (and uses ~45 MB instead of ~190 MB while open).

### Game Mode: "Best Mode" (one click, fully reversible)

- One button (Game Mode page, dashboard or the tray menu) gets the PC ready for a game; a game
  profile can also turn it on by itself when that game starts. Turning it off, closing the game,
  exiting the app or the next start after a crash puts everything back.
- What it does is chosen once for all games:
  - **Power mode "Best performance"** (Windows 11 Settings → Power, no administrator rights). With
    another power plan, the "High performance" plan is used if it exists. A mode the user changes
    in the meantime is kept.
  - **Windows Game Mode** is turned on only if the user had turned it off.
  - **Background apps:** the page lists the apps that are open; for each one the user picks
    *Leave alone*, *Lower priority* or *Close*. Nothing is touched by default. "Close" first asks
    the app to close like its X button, and ends it only if it is still running after 5 seconds
    (tray apps); closed apps can be started again afterwards (as the normal user, at normal
    priority). Windows parts, launchers (Steam, Epic, ...), anti-cheat services, security software
    and games never appear in the list and are never touched.
  - **Game priority** (per profile, *Above normal* or *High*): only for games without anti-cheat.
    Games with anti-cheat (or unknown) are never opened.
  - **Temp cleaning** (off by default, cannot be undone): files older than 1 day in the user's own
    Temp folder, files in use are skipped, background disk priority.
  - **Standby memory purge** (off by default): needs administrator rights; skipped otherwise.
- Notifications are not changed by the app: Windows 11 silences them by itself while a game is
  played ("Do not disturb" → "when playing a game"); the page links to that setting.
- After each run the page lists what was done, skipped or already set.

### Graphics tips (shown only, never applied)

- The Graphics Tips page shows, setting by setting, what to choose in a game's **own** settings
  menu, with a short reason for each. The user makes the changes in the game. The app writes
  nothing to any game file, game settings file or the game itself, so there is nothing for
  anti-cheat to object to.
- The advice follows the user's preference per game (*FPS first*, *Balanced*, *Quality first*,
  stored in the game's profile) and the PC's level (*Entry*, *Mid*, *High*). A weaker PC moves
  one step towards FPS; a stronger one gets the quality values for "Balanced".
- The level is a rough guess from the graphics card model (read with DXGI, the standard Windows
  adapter list), lowered when memory or the processor would hold games back. The user can pick
  the level by hand. The hardware is read once, when the page is first opened.
- Advice for the 51 built-in games and general tips for every other game:
  [`src/GamerControlPanel.App/Data/graphics.json`](src/GamerControlPanel.App/Data/graphics.json),
  with its source and review date. Setting names are as in each game's English menu; games
  whose menus change often are marked "medium confidence". A `graphics.json` in a `Data` folder
  next to the exe replaces the built-in one.
- Next to each tip there is a **"what you chose in the game"** box: the user types the value they
  actually picked (saved in the game's profile; a value that differs from the tip is marked).
  Users can also add **their own rows** (name + value, up to 30 per game), which is how a game the
  app does not know gets a full list: it starts with the general tips for the PC's level, and the
  user adds the game's own settings.
- Each game profile has a notes field for what the user changed and what worked. One click adds
  the last play session of that game to the notes (date, preset, play time, average FPS and 5 %
  low if the overlay showed FPS, highest GPU temperature), so the effect of a change can be
  compared session by session.

### Play history (dashboard)

- The dashboard shows the last game played: how long it was open, how long it was actually in
  front, its average FPS (only when the overlay counted FPS), the highest GPU and CPU
  temperature, and how much load this app put on the PC meanwhile. Below: play time today and
  in the last 7 days, and the most played games. A game being played right now is shown live.
- The temperatures are read every 5 seconds while a game is open, also with the overlay off
  (Settings → "Record temperature for the play history"; on by default, CPU temperature only if
  it is turned on). With the overlay on, its own readings are reused: nothing is read twice.
- Stored only on this PC (`play-stats.json`, last 200 sessions, sessions under 10 seconds are
  ignored); "Clear history" deletes it.

### Performance Test

- The Performance Test page measures this app's own processor and memory use in the situations
  it has during a game: idle, crosshair on, performance overlay with sensors on (5 seconds each,
  test windows shown in the middle of the screen; it refuses to run while a game is open).
  Before each step the app gets up to 10 seconds to settle, so one-time work (.NET optimizing its
  code right after start, opening the sensors) is not counted; a load that stays high still is.
- Results are shown as share of the whole processor and as processor milliseconds per second,
  rated *very light* (≤ 0.3 % of all cores), *light* (≤ 1 %) or *higher than expected* (also when
  private memory goes above 250 MB).
- The page also shows what was recorded during the last real game session (from Windows' own
  process CPU counter, read at the start and end of the game: no extra measuring in the game).
- Measured on the development PC (20 logical processors, window open, software rendering):
  idle 3–18 ms/s, crosshair 6–12 ms/s (with "hide while scoped" on; the key check itself is about
  3–4 ms/s), overlay with sensors 19–28 ms/s, 55–100 MB, all
  *very light*.

### Performance overlay (FPS, temperatures, usage)

- A small separate window in the chosen corner of the game: FPS, CPU usage, GPU usage and
  temperature, RAM, the app's own load, and (optional) CPU temperature. Shown only while that
  game is in front; never on the desktop. **Ctrl+Alt+F11** (changeable) hides and shows it.
- Sensors are read every 1 or 2 seconds (Settings), only while the overlay is on screen, on a
  background thread; the text is redrawn only when a value changes. The sensor library and the
  FPS session start when the game starts and are released when it closes.
- **GPU** usage/temperature: LibreHardwareMonitor through the vendor's own driver interface
  (NVIDIA NVAPI, AMD ADL, Intel). No driver install, no administrator rights. The card can be
  chosen in Settings (automatic = dedicated card first).
- **FPS:** counted like PresentMon does, from Windows' own Direct3D frame events (ETW). Nothing
  touches the game. Covers DirectX 9–12 games; OpenGL and some Vulkan games show —. Windows
  allows these events only for administrators and members of "Performance Log Users", so the
  user picks one way in Settings:
  1. *One-time permission (recommended):* adds the account to "Performance Log Users" through
     one UAC prompt; works after signing out and in once. The app stays a normal-user app.
  2. *Always run as administrator:* UAC prompt at start; with "Start with Windows" the elevated
     copy uses a Task Scheduler task so sign-in does not prompt.
  3. *No FPS:* everything else works without it.
- **CPU temperature** is **off by default**. It needs the separately installed
  [PawnIO](https://github.com/namazso/PawnIO.Setup/releases) driver and administrator rights.
  Some anti-cheats (for example FACEIT) may refuse to run while such a driver is loaded, so the
  app explains this and leaves the choice to the user. The app never installs a driver.
- Like the crosshair, it shows in borderless and windowed games, not in exclusive fullscreen.

### Crosshair

- A separate, always-on-top, click-through window that never takes focus (no injection). It
  is drawn once when a setting changes (pure C# anti-aliased rasterizer) and then costs nothing.
- A game profile's crosshair shows only while that game is in front, at the center of the
  game's window; Alt+Tab to another app hides it. Never on the desktop.
- **Ctrl+Alt+F10** (changeable) hides and shows it; "Show on screen for 5 s" tests it without a
  game. The settings preview uses real screen pixels, so it matches the game at any Windows
  display scaling.
- Shows in borderless and windowed games, not in exclusive fullscreen.
- **Hide while scoped** (per profile, off by default): the scope has its own crosshair, so ours
  turns see-through while the player looks through it. The scope key can be any mouse button or
  key (right click by default), held down or pressed once to open and again to close.
  - The key's up/down state is read about 64 times a second with `GetAsyncKeyState`, only while
    that game is in front. No input hook (so no added mouse delay); nothing is sent, blocked or
    recorded.
  - The game is never asked whether the scope is open. With "press once" the app counts presses,
    so a scope that closes by itself (weapon switch, death) or has two zoom levels can get out of
    step; hiding and showing the crosshair with its shortcut, or Alt+Tab, starts the count over.
  - Windows does not report keys pressed in a game that runs as administrator, unless this app
    runs as administrator too.

### Display adjustments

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

### Resolution (4:3 stretched)

- Pick a resolution before starting a game: every mode the monitor lists (16:9, 16:10, 4:3,
  5:4, ...; nothing below 800×600, no custom resolutions), **Stretched** or **Black bars**. The
  main screen is switched at once with `ChangeDisplaySettingsEx(CDS_FULLSCREEN)`: temporary,
  never saved in Windows' settings, so desktop icons and windows are not rearranged.
- Like Windows, the new mode must be confirmed within 15 seconds or it is undone.
- Or per game: Profiles → the game → **Resolution** tab. That resolution is switched to (without
  asking) when the game is detected, and undone when it closes. A "windowed fullscreen" game that
  was already drawing at the old size may need one restart to pick it up.
- The desktop resolution comes back when the game that was played with it closes, on exit, and
  after a crash at the next start (the original mode is journaled first). Optionally it also
  comes back while the player is Alt+Tabbed out (switched after a 1-second pause, so a quick
  Alt+Tab does not flicker).
- Stretching is only a request to the graphics card (`DMDFO_STRETCH`). Some setups ignore it
  (hybrid-graphics laptops whose panel is driven by the integrated GPU, a second monitor,
  some DSC monitors); the page then says the picture may have black bars.
- Same as changing the resolution in Windows' display settings: the game, its files and its
  anti-cheat are never touched. No anti-cheat vendor has said it forbids this and no ban for it
  is known. Stretching through a game's config file is not offered.

### Play (installed games)

- Installed games are found from the stores' own local lists, read only: Steam
  (`libraryfolders.vdf` + `appmanifest_*.acf`), Epic Games Launcher (`Manifests\*.item`),
  Riot Client (`RiotClientInstalls.json` + `Metadata\*\*.product_settings.yaml`) and Ubisoft
  Connect (`HKLM\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\<id>`, `InstallDir`). A store game
  is matched to the game list by looking for the game's exe name in its install folder (file
  names only; nothing is opened). This runs only when the Games or Profiles page is opened.
- **Play** prepares the profile first: if the game's profile has a resolution, the screen
  switches to it before the game starts, so a "windowed fullscreen" game opens with it. If the
  game does not show up within 2 minutes (and none of its processes runs), the desktop
  resolution comes back.
- Then the game is started exactly like the store's own Play button or desktop shortcut:
  `steam://rungameid/<id>`, the Epic launcher's `com.epicgames.launcher://apps/...?action=launch`
  link, `RiotClientServices.exe --launch-product=<game> --launch-patchline=live`, or
  `uplay://launch/<id>`. For other launchers (Battle.net, EA app...) the player picks the game's
  shortcut once.
- If the app runs as administrator, the game is opened through the desktop's Explorer
  (`IShellDispatch2::ShellExecute` of the desktop's shell view, Microsoft's documented way), so it
  does not inherit administrator rights.

### Sensitivity converter

- Converts hip-fire mouse sensitivity between games by keeping the same cm/360 (mouse travel
  for a full turn): `target = sens × yaw(from) × DPI(from) / (yaw(to) × DPI(to))`. Shows the
  value rounded as the target game's menu takes it, the cm/360, eDPI, and the value in every game.
- Each game's yaw (degrees per mouse count at sensitivity 1, default FOV and options) is in
  `Data\sensitivity.json`, with sources: Counter-Strike 2, Valorant, Apex Legends, Overwatch 2,
  Fortnite, Rainbow Six Siege X, Call of Duty, Team Fortress 2, Destiny 2, and (marked "not fully
  confirmed": sources differ a little) Marvel Rivals, Deadlock, Escape from Tarkov. Games whose
  sensitivity is not linear or could not be confirmed (PUBG, Battlefield 6, Rust, THE FINALS...)
  are not listed rather than guessed.
- Arithmetic only: no game, file or setting is touched.

### Safety principles

- No code injection, no hooks into games, no DLLs in game processes. Overlays are separate,
  click-through windows.
- No macros or input automation. Global hotkeys use `RegisterHotKey`, not keyboard hooks. The
  scope key ("hide while scoped") is only looked at with `GetAsyncKeyState`, never sent or blocked.
- Game detection never opens a game's process: it uses Windows' foreground-window
  notification and the process list (the same list Task Manager shows). While a game runs, one
  check every 2 seconds sees whether its window still exists; with no game, nothing runs.
- Games with anti-cheat are never touched: no process access, no file writes, no priority
  changes.
- No game's settings files are ever written (not even for games without anti-cheat): graphics
  tips are only shown, the user applies them in the game.
- Every system change is written to a restore journal *before* it is made and is reverted when
  the game closes, on exit, or on the next start after a crash.
- Runs as a normal user. Features that need administrator rights say so and ask only when
  turned on (always through the normal Windows UAC prompt).
- Installs no drivers. Hardware sensors are read through the GPU vendor's driver interface;
  CPU temperature uses PawnIO only if the user installed it and turned the option on.

## For developers

### Build from source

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
| `--replace` | Wait for the running copy to exit, then take over (used by "Restart as administrator") |
| `--grant-etw <sid>` | Elevated helper behind "Give permission once": adds the account to "Performance Log Users", then exits |

### Project layout

```
src/GamerControlPanel.Core    UI-independent logic: models, storage, restore journal,
                              localization, process tuning, crosshair geometry,
                              sensors (LibreHardwareMonitor), FPS counter (ETW),
                              Best Mode (power mode, priorities, app closing, cleanup),
                              hardware level (DXGI), graphics advice, play statistics
src/GamerControlPanel.App     WPF (MVVM) UI, tray icon, dark theme, language files
tests/GamerControlPanel.Core.Tests
installer/GamerControlPanel.iss   Inno Setup installer script
tools/publish.ps1             Builds the release files (setup + portable exe)
tools/make-icon.ps1           Regenerates the app icon
docs/images                   README screenshots
```

User data lives in `%APPDATA%\GamerControlPanel\`:
`settings.json`, `profiles/*.json`, `play-stats.json`, `backups/`, `logs/`, `restore-journal.json`.

### Game list

The built-in list is [`src/GamerControlPanel.App/Data/games.json`](src/GamerControlPanel.App/Data/games.json)
(51 of the most played games on Steam, Epic and their own launchers; the full list is under
[Features](#features)), with its source and review date. Entries with `"confidence": "low"` have
an exe name that still needs confirming on a real install. Exe names that other programs use too
(for example Unreal Engine's `Client-Win64-Shipping.exe`) also need a word from the window title
(`"windowTitleContains"`). `"antiCheat": false` is only set for games known to ship without one;
anything uncertain counts as protected. A custom game that a newer built-in list covers is
dropped on start, and its profile moves to the built-in entry. To update the list without a new build, put a `games.json` in a `Data` folder next to
`GamerControlPanel.exe`. Users add their own games on the Games page (stored in
`%APPDATA%\GamerControlPanel\custom-games.json`).

`dotnet test` skips the tests that touch the real desktop; run them with
`$env:GCP_INTEGRATION=1` (they open Character Map for a moment and change the screen gamma and
colors for half a second, then restore them).

### Adding a language

Copy `src/GamerControlPanel.App/Languages/en.json` to `<code>.json` (for example `de.json`),
set `code`, `name` and `englishName`, and translate the values. The language appears in
Settings automatically. `dotnet test` fails if a key is missing or extra.

Built-in languages are embedded in the exe. To try a translation without building, put the file
in a `Languages` folder next to `GamerControlPanel.exe`; it is loaded on start.

### Third-party components

| Component | Use | License |
|---|---|---|
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MVVM helpers | MIT |
| [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | GPU/CPU sensors (unmodified; source at the link) | MPL-2.0 |
| [Microsoft.Diagnostics.Tracing.TraceEvent](https://github.com/microsoft/perfview) | Reading the Direct3D frame events (FPS) | MIT |
| [BlackSharp.Core](https://github.com/Blacktempel/BlackSharp), [DiskInfoToolkit](https://github.com/Blacktempel/DiskInfoToolkit) | Used by LibreHardwareMonitorLib (unmodified) | MPL-2.0 |
| [HidSharp](https://software.seekye.com/hidsharp) | Used by LibreHardwareMonitorLib | Apache-2.0 |

All are included unmodified. Copyright lines and license texts:
[`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt) (installed next to the app as well).

## Roadmap

1. ✅ Skeleton and profile system
2. ✅ Game list and detection (built-in list + custom games)
3. ✅ Brightness / gamma / color filters
4. ✅ Crosshair overlay
5. ✅ FPS and temperature overlay
6. ✅ Game mode and FPS boost (safe, reversible)
7. ✅ Per-game graphics recommendations (shown only)
8. ✅ Performance overhead test and optimization, play history

After the 8 stages: 51 built-in games (v0.9); resolution switching for 4:3 stretched, Play button and
sensitivity converter (v0.10); crosshair hidden while scoped in, English as the first language (v0.11).

## License

[MIT](LICENSE) © 2026 DeadWolf1481. Anyone may use, change and share the app and its code, also
commercially, as long as the copyright notice and the license text are kept.
