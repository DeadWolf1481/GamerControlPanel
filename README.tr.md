<div align="center">

<img src="docs/images/logo.png" width="96" alt="Oyuncu Kontrol Paneli" />

# Oyuncu Kontrol Paneli

[English](README.md) · **Türkçe** · Windows 10 / 11

Oyuncular için hafif bir yardımcı uygulama: oyun başına profiller, nişangah, FPS ve sıcaklık
overlay'i, tek tıkla "En İyi Mod", oyun oyun grafik önerileri ve oyun geçmişi.<br/>
**En önemli kural: sıfır FPS kaybı.**

[![Son sürüm](https://img.shields.io/github/v/release/DeadWolf1481/GamerControlPanel?label=s%C3%BCr%C3%BCm&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)
[![İndirme](https://img.shields.io/github/downloads/DeadWolf1481/GamerControlPanel/total?label=indirme&color=4f8cff)](https://github.com/DeadWolf1481/GamerControlPanel/releases)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-2ea44f)](LICENSE)
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6)

### [⬇️ İndir (kurulum dosyası, 4 MB)](https://github.com/DeadWolf1481/GamerControlPanel/releases/latest)

[Kurulum](#kurulum-2-dakika) · [Ekran görüntüleri](#ekran-görüntüleri) · [Neler yapar?](#neler-yapar) ·
[Ban riski var mı?](#ban-riski-var-mı) · [Sık sorulan sorular](#sık-sorulan-sorular)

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
4. Başlat menüsünden **Gamer Control Panel**'i aç. Desteklenen bir oyunu açtığında uygulama
   onu kendisi tanır; oyun sırasında sistem tepsisinde (saatin yanında) bekler.
5. Uygulama ilk açılışta İngilizce gelir. Türkçe yapmak için **Settings → Language → Türkçe**'yi
   seç; hemen değişir.

> **Kurulum istemiyorsan:** aynı sayfadaki `GamerControlPanel-v…-portable.exe` dosyasını indirip
> çalıştır. Bunun için .NET 10 Masaüstü Çalışma Zamanı gerekir; yoksa Windows indirme bağlantısını
> gösterir.
>
> **Kaldırmak için:** Windows Ayarları → Uygulamalar → Gamer Control Panel → Kaldır. Uygulamanın
> yaptığı her değişiklik kapanırken geri alınır.

## Ekran görüntüleri

| Ana panel ve oyun geçmişi | Oyun Modu ("En İyi Mod") |
|---|---|
| ![Ana panel](docs/images/tr/dashboard.png) | ![Oyun Modu](docs/images/tr/game-mode.png) |
| **Grafik önerileri** | **Performans testi** |
| ![Grafik önerileri](docs/images/tr/graphics.png) | ![Performans testi](docs/images/tr/performance-test.png) |

## Neler yapar?

<img src="docs/images/tr/overlay.png" align="right" width="200" alt="Performans overlay'i" />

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
- **İngilizce ve Türkçe** arayüz (ilk açılışta İngilizce; Settings → Language → Türkçe).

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


## Daha fazlası

Özelliklerin ayrıntılı çalışma biçimi, güvenlik ilkeleri ve kaynak koddan derleme:
[English README](README.md#how-it-works).

## Lisans

[MIT](LICENSE) © 2026 DeadWolf1481. Herkes uygulamayı ve kodunu kullanabilir, değiştirebilir ve
paylaşabilir; telif satırı ve lisans metni korunmak şartıyla.
