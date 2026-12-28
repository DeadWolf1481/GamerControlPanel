<div align="center">

<img src="docs/images/logo.png" width="96" alt="Oyuncu Kontrol Paneli" />

# Oyuncu Kontrol Paneli

**Gamer Control Panel** · Windows 10 / 11

Oyuncular için hafif bir yardımcı uygulama: oyun başına profiller, nişangah, FPS ve sıcaklık
overlay'i, tek tıkla "En İyi Mod", oyun oyun grafik önerileri ve oyun geçmişi.<br/>
**En önemli kural: sıfır FPS kaybı.**

[![Son sürüm](https://img.shields.io/github/v/release/DeadWolf1481/GamerControlPanel?label=s%C3%BCr%C3%BCm&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)
[![İndirme](https://img.shields.io/github/downloads/DeadWolf1481/GamerControlPanel/total?label=indirme&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-2ea44f)](LICENSE)
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6)

### [⬇️ İndir (kurulum dosyası, 4 MB)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)

[Kurulum](#kurulum-2-dakika) · [Ekran görüntüleri](#ekran-görüntüleri) · [Neler yapar?](#neler-yapar) ·
[Ban riski var mı?](#ban-riski-var-mı) · [Sık sorulan sorular](#sık-sorulan-sorular) · [English](#english)

</div>

## Kurulum (2 dakika)

1. **[Son sürümün sayfasını aç](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)**,
   sayfanın altındaki **Assets** bölümünde `GamerControlPanel-Setup-v….exe` dosyasına tıkla
   (yaklaşık 4 MB).
2. İndirilen dosyaya çift tıkla ve kurulumu bitir. Yönetici izni gerekmez.
   - Bilgisayarda .NET 10 Masaüstü Çalışma Zamanı yoksa kurulum onu Microsoft'tan bir kez indirir
     (yaklaşık 57 MB). Windows yalnızca bu adım için izin ister.
3. **"Windows bilgisayarınızı korudu"** uyarısı çıkarsa **Ek bilgi → Yine de çalıştır**'a tıkla.
   Uygulama yeni ve henüz dijital olarak imzalı olmadığı için bu uyarı çıkar.
4. Başlat menüsünden **Oyuncu Kontrol Paneli**'ni aç. Desteklenen bir oyunu açtığında uygulama
   onu kendisi tanır; oyun sırasında sistem tepsisinde (saatin yanında) bekler.

> **Kurulum istemiyorsan:** aynı sayfadaki `GamerControlPanel-v…-portable.exe` dosyasını indirip
> çalıştır. Bunun için .NET 10 Masaüstü Çalışma Zamanı gerekir; yoksa Windows indirme bağlantısını
> gösterir.
>
> **Kaldırmak için:** Windows Ayarları → Uygulamalar → Oyuncu Kontrol Paneli → Kaldır. Uygulamanın
> yaptığı her değişiklik kapanırken geri alınır.

## Ekran görüntüleri

| Ana panel ve oyun geçmişi | Oyun Modu ("En İyi Mod") |
|---|---|
| ![Ana panel](docs/images/dashboard.png) | ![Oyun Modu](docs/images/game-mode.png) |
| **Grafik önerileri** | **Performans testi** |
| ![Grafik önerileri](docs/images/graphics.png) | ![Performans testi](docs/images/performance-test.png) |

## Neler yapar?

<img src="docs/images/overlay.png" align="right" width="200" alt="Performans overlay'i" />

- **FPS ve sıcaklık overlay'i:** oyunun köşesinde FPS, CPU/GPU kullanımı, GPU sıcaklığı, RAM ve
  uygulamanın kendi yükü. **Ctrl+Alt+F11** ile aç/kapat. FPS izni ve CPU sıcaklığı tamamen senin
  tercihine bırakılır.
- **Nişangah:** oyunun ortasında, tıklamayı geçiren ayrı bir pencere. Oyuna hiçbir şey eklenmez.
  **Ctrl+Alt+F10** ile aç/kapat. İstersen dürbün açılınca kendiliğinden gizlenir: dürbün tuşunu
  (sağ tık, sol tık ya da başka bir tuş) ve "basılı tut / bas-aç" seçimini oyun profilinden yaparsın.
- **En İyi Mod:** tek tıkla güç modunu "En iyi performans"a alır, seçtiğin arka plan
  uygulamalarının önceliğini düşürür veya kapatır, istersen geçici dosyaları temizler. Her
  değişiklik önce kaydedilir, kapatınca geri alınır. Oyun profili isterse oyun açılınca
  kendiliğinden açılır.
- **Grafik önerileri:** 51 oyun için oyunun kendi ayar menüsünde neyi seçmen gerektiğini,
  nedeniyle birlikte gösterir. Tercihin (FPS öncelikli / Dengeli / Kalite öncelikli) ve
  bilgisayarının seviyesi dikkate alınır. Listede olmayan oyunlar için genel öneriler çıkar;
  oyunda seçtiğin değerleri ve kendi ayar satırlarını yazabilir, son oyun oturumunu (FPS, sıcaklık,
  süre) tek tıkla notlarına ekleyebilirsin.
- **Oyun profilleri:** her oyuna ayrı nişangah, overlay, ekran ayarı ve En İyi Mod. Oyun
  açılınca kendiliğinden uygulanır, kapanınca geri alınır.
- **Ekran ayarları:** parlaklık, kontrast, gamma, gece modu, doygunluk ve renk körlüğü filtreleri.
  Masaüstün hiç değişmez; ayarlar yalnızca oyun açıkken geçerli olur. **Ctrl+Alt+F9** hepsini
  kapatıp açar.
- **Çözünürlük (4:3 uzatılmış):** oyuna girmeden önce monitörünün listelediği çözünürlüklerden
  birini seç (16:9, 16:10, 4:3, 5:4...), görüntü uzatılmış ya da siyah bantlı olsun. Oyun kapanınca
  masaüstün kendiliğinden eski haline döner; istersen Alt+Tab'da da döner. Windows'un ekran
  ayarından çözünürlük değiştirmekle aynı şey: oyuna ve dosyalarına dokunulmaz.
  Her oyunun profilinde (Profiller → Çözünürlük sekmesi) kendi çözünürlüğü de seçilebilir; o oyun
  açılınca kendiliğinden geçilir.
- **Tek tıkla oyna:** Steam, Epic Games, Riot Client ve Ubisoft Connect'te yüklü oyunlar kendiliğinden bulunur
  (yalnızca mağazanın kendi listesi okunur). "Oyna"ya basınca önce oyunun profili hazırlanır
  (profilde çözünürlük seçtiysen hemen ona geçilir, oyun doğrudan onunla açılır), sonra oyun
  mağazanın kendi "Oyna" düğmesiyle aynı şekilde başlatılır. Battle.net, EA app gibi başlatıcılar
  için oyunun kısayolunu bir kez seçmen yeter.
- **Hassasiyet çevirici:** bir oyundaki fare hassasiyetini başka bir oyuna çevirir (ör. CS2 →
  VALORANT; 12 oyun); tüm oyunlardaki karşılığını, 360° dönüş mesafesini (cm/360) ve eDPI'ı da
  gösterir.
  Sadece hesaplama: değeri oyunun ayarlarına sen yazarsın.
- **Oyun geçmişi:** son oyunun açık kaldığı ve önde olduğu süre, ortalama FPS, en yüksek GPU/CPU
  sıcaklığı, bugün ve son 7 günde oynanan süre, en çok oynanan oyunlar.
- **Performans testi:** uygulamanın kendi işlemci ve bellek yükünü ölçer; sonuç "çok hafif /
  hafif / beklenenden yüksek" diye gösterilir.
- **Türkçe ve İngilizce** arayüz.

**Tanıdığı oyunlar (51):** Steam, Epic ve kendi başlatıcılarında en çok oynananlar.

- **Rekabetçi / nişancı:** Counter-Strike 2, VALORANT, Fortnite, PUBG: Battlegrounds, Apex Legends,
  Call of Duty, Overwatch, Rainbow Six Siege X, Marvel Rivals, THE FINALS, Battlefield 6,
  ARC Raiders, Escape from Tarkov, Delta Force, Arena Breakout: Infinite, Hunt: Showdown 1896,
  Deadlock, Team Fortress 2, War Thunder
- **MOBA / spor / yarış:** League of Legends, Dota 2, Rocket League, EA SPORTS FC, Forza Horizon 6
- **Aksiyon / co-op:** HELLDIVERS 2, Destiny 2, Warframe, NARAKA: BLADEPOINT, Dead by Daylight,
  Fall Guys
- **Açık dünya / RPG:** GTA V, Red Dead Redemption 2, Cyberpunk 2077, ELDEN RING, Baldur's Gate 3,
  The Witcher 3, Monster Hunter Wilds, Path of Exile 2, Phantom Blade Zero, AION 2
- **Gacha:** Genshin Impact, Honkai: Star Rail, Zenless Zone Zero, Wuthering Waves
- **Hayatta kalma / simülasyon:** Minecraft, Roblox, Rust, Palworld, Valheim, DayZ,
  Euro Truck Simulator 2

Listede olmayan bir oyunu Oyunlar sayfasından tek tıkla ekleyebilirsin.

## Ban riski var mı?

Uygulama, anti-cheat'in sorun çıkarabileceği hiçbir şeyi yapmaz:

- Oyunun içine kod, hook veya DLL eklemez. Nişangah ve overlay ayrı pencerelerdir.
- Makro veya tuş otomasyonu yoktur. "Dürbünde gizle" ayarı açıksa, oyun öndeyken yalnızca seçtiğin
  tuşun basılı olup olmadığına bakılır: hiçbir tuş gönderilmez, engellenmez veya kaydedilmez.
- Anti-cheat'li oyunlara hiç dokunmaz: oyunun işlemine erişmez, önceliğini değiştirmez,
  dosyalarına yazmaz.
- Hiçbir oyunun ayar dosyasına yazmaz. Grafik önerileri yalnızca gösterilir; ayarı oyunun içinden
  sen yaparsın.
- Çözünürlük sayfası yalnızca Windows'un ekran ayarını geçici olarak değiştirir (Windows ayarlarından
  ya da ekran kartı panelinden yapmakla aynı şey). Hiçbir anti-cheat bunu yasakladığını söylemedi,
  bilinen bir ban vakası yok. Oyunun ayar dosyasını düzenleyerek uzatma yapılmaz.
- "Oyna" düğmesi oyunu Steam, Epic Games, Riot Client ya da Ubisoft Connect'in kendi bağlantısıyla (ya da senin
  seçtiğin kısayolla) açar; oyunu mağazadan başlatmakla aynı şey. Yüklü oyunları bulmak için
  yalnızca mağazanın kendi listesi okunur ve klasördeki dosya adlarına bakılır, hiçbir dosya açılmaz.
- Hassasiyet çevirici yalnızca hesaplama yapar; oyuna ya da ayarlarına dokunmaz.
- Sürücü kurmaz. CPU sıcaklığı için gereken PawnIO sürücüsü varsayılan olarak kapalıdır; bazı
  anti-cheat'ler (ör. FACEIT) bu sürücü yüklüyken açılmayabilir, uygulama bunu açıkça söyler.

Oyun şirketlerinin kuralları zamanla değişebilir. Bir anti-cheat uyarısı görürsen ilgili özelliği
kapat ve bir [Issue](https://github.com/DeadWolf1481/GamerControlPanel/issues) aç.

## Sık sorulan sorular

**Overlay'de FPS yerine "—" görünüyor.**
Windows FPS verisini yalnızca yöneticilere ve "Performance Log Users" grubuna açar. Ayarlar → FPS
izni → **Tek seferlik izin ver**'e tıkla, sonra Windows oturumunu bir kez kapatıp aç. OpenGL ve bazı
Vulkan oyunlarında FPS gösterilemez.

**Nişangah veya overlay oyunda görünmüyor.**
Oyunu **Kenarlıksız (Borderless)** ya da **Pencereli** modda çalıştır. Özel tam ekran (exclusive
fullscreen) modunda ayrı pencereler oyunun üstünde görünemez.

**Oyunum listede yok.**
Oyunu aç, sonra uygulamada Oyunlar sayfasına dön: son açık program tek tıkla oyun olarak eklenir.
Grafik Önerileri sayfasında bilgisayarına göre genel öneriler çıkar; kendi ayarlarını da
ekleyebilirsin.

**CPU sıcaklığı görünmüyor.**
Varsayılan olarak kapalıdır. Açmak için PawnIO sürücüsü ve yönetici izni gerekir; Ayarlar'da
adım adım anlatılır.

**4:3 uzatılmış nasıl oynarım?**
Çözünürlük sayfasında 4:3 bir çözünürlüğe (ör. 1280×960) tıkla, "Kalsın" de, sonra oyunu aç. Oyun
"Tam ekran" moddaysa oyunun içinden de aynı çözünürlüğü seç. VALORANT ve Overwatch 2 4:3'te
siyah bant koyar, uzatmaz. Bazı laptoplarda (ekranı dahili ekran kartı sürüyorsa) ekran kartı
uzatmayı yapmayabilir; o zaman ekran kartı panelinde ölçeklendirmeyi "Tam ekran" yap.

**Uygulama FPS'imi düşürür mü?**
Oyun sırasında tepside, düşük öncelikte ve verimlilik modunda bekler (yaklaşık 3 MB bellek).
Performans Testi sayfasından kendi bilgisayarında ölçebilirsin.

**Verilerim bir yere gönderiliyor mu?**
Hayır. Ayarlar, profiller ve oyun geçmişi yalnızca bilgisayarındaki
`%APPDATA%\GamerControlPanel` klasöründe tutulur.

---

<a id="english"></a>

## English

A lightweight Windows companion app for gamers: per-game profiles, display adjustments,
crosshair and performance overlays, a reversible "Best Mode", graphics setting tips and play
history. The interface is in Turkish and English.

**Rule #1: zero FPS cost.** The app sits in the tray while you play, runs at Below Normal
priority with Windows 11 efficiency mode (EcoQoS), polls nothing when idle, and gives its memory
back to Windows (about 3 MB in Task Manager while in the tray). Its window is drawn by the CPU,
not the GPU: it never shares the graphics card with your game (and uses ~45 MB instead of ~190 MB
while open).

> Status: **all 8 stages done** (profiles, tray, TR/EN UI, game detection, display adjustments,
> crosshair, FPS / temperature overlay, Best Mode, graphics tips, play history, performance test),
> plus 4:3 stretched resolution switching, a Play button for installed games and a sensitivity
> converter.
> See the roadmap.

### Download and install

1. Open the **[latest release](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)**
   and download `GamerControlPanel-Setup-vX.Y.Z.exe` under **Assets** (about 4 MB).
2. Double-click it and follow the wizard (Turkish or English). No administrator rights needed.
   If the PC does not have the .NET 10 Desktop Runtime yet, setup downloads it from Microsoft
   (about 57 MB, once); only that step asks for administrator permission.
3. Start it from the Start menu. Uninstall it from Windows Settings → Apps like any other app.

Windows may show "Windows protected your PC" (SmartScreen) because the app is new and not
code-signed yet: click **More info → Run anyway**.

No-install option: `GamerControlPanel-vX.Y.Z-portable.exe` (about 8 MB). It needs the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0); if that is missing,
Windows shows a download link when you start it.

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
(51 of the most played games on Steam, Epic and their own launchers; the full list is in the
Turkish section above), with its source and review date. Entries with `"confidence": "low"` have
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

After the 8 stages: 51 built-in games (v0.9), resolution switching for 4:3 stretched (v0.10), Play button
and sensitivity converter (v0.10).

## License / Lisans

[MIT](LICENSE) © 2026 DeadWolf1481. Anyone may use, change and share the app and its code, also
commercially, as long as the copyright notice and the license text are kept.

Herkes uygulamayı ve kodunu kullanabilir, değiştirebilir ve paylaşabilir; telif satırı ve lisans
metni korunmak şartıyla.
