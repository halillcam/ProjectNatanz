# Project Natanz — Mimari

## Katmanlar ve bağımlılık yönü

```
ProjectNatanz.App  (WinForms, net8.0-windows)  ──►  ProjectNatanz.Core  (net8.0, UI bağımlılığı yok)
```

Bağımlılık yalnızca içe doğrudur: `Core` hiçbir UI / WinForms tipini bilmez; `App` Core'u kullanır.
Core'un kendi içindeki yön (dıştan içe):

```
Modules ──► Protocol ──► State ──► Data
   │            │
   └──► Network ◄┘        Config (ayar POCO'ları, her katmandan okunur)
Launch / Platform: işletim sistemi ile konuşan altyapı (hosts, portproxy, pktmon, ses, hotkey, client süreci)
```

## Klasörler (`src/ProjectNatanz.Core`)

| Klasör | Sorumluluk |
|---|---|
| `Network/` | TCP proxy (`BotProxy`, `ProxySession`; `ClientOwnership`: bot yalnızca kendi başlattığı client PID’ine bağlanır, diğer client’lar işlenmeden aktarılır), `Packet`, paket logu, `Security/` (Blowfish, SRO handshake) |
| `Protocol/` | Opcode tablosu (`AgentOpcodes`), istemci paket üreticileri (`GamePackets`), sunucu paket ayrıştırıcıları: `AgentPacketHandler.*.cs` (CharData, Spawn, Party, Chat, Character, Combat, Inventory), `SpawnParser`, `ItemParser` |
| `State/` | Oyun durumu: `GameState`, `Character`, `Entity`, `InventoryItem`, `PartyMember`, `Position`, `ChatMessage` |
| `Data/` | Media.pk2 verisi: `ItemDatabase` (pk2 okuma, skilldata enc çözme), `ItemInfo`, `SkillInfo`, `CharacterObjInfo`, gömülü `skilldata_enc.key` |
| `Modules/` | Bot modülleri (`IBotModule`): Koruma, Saldırı, Toplama, Şehir döngüsü, Alana dönüş (`ReturnToAreaController`), Oto giriş (`AutoLogin/`), Parti CMD, Otomatik Res, Target Bot (`TargetSupportController`), Target Support (`Targeting/`), GM radarı, Ekstra; `BotEngine` |
| `Config/` | `settings.json` / `profiles/*.json` POCO'ları (sınıf başına bir dosya; JSON şekli sabit) |
| `Launch/` | Client başlatma, client penceresi, Fake Console yaması |
| `Platform/` | hosts / portproxy yönlendirme, TCP port izleme (pktmon), harici bağlantı denetimi, global hotkey, uyarı sesi |

## App (`src/ProjectNatanz.App`)

| Dosya | Sorumluluk |
|---|---|
| `MainForm.cs` | Alanlar, kurucu (modüllerin oluşturulması ve olay bağlantıları), form yaşam döngüsü |
| `MainForm.Layout.cs` | Kabuk düzeni: sol menü, üst durum çubuğu, sayfa alanı, alt dock |
| `MainForm.Session.cs` | Oturum başlatma (proxy → portproxy → hosts → client), Media.pk2 yükleme, Fake Console |
| `MainForm.Log.cs` / `Refresh.cs` / `Settings.cs` / `Tray.cs` | Log konsolu, periyodik UI yenileme, ayar/profil senkronu, sistem tepsisi |
| `Pages/MainForm.<Sayfa>Page.cs` | Her sayfanın kontrolleri, kurucusu ve yenileme metotları (sayfa başına bir dosya) |
| `Pages/MainForm.PageKit.cs` | Sayfa kurucularının ortak yardımcıları (başlık, alan, ayar bağlama) |
| `Ui/` | Özel çizilmiş kontroller ve tema (`Theme`, `Layout`, `Controls`, `ListView`, `Shell`, `NStatTile`, `NBrandBlock`) |
| `Strings.cs` | Tüm UI / log metinleri (`L.T` / `L.F`) |

## Kurallar

- Yeni opcode → `Protocol/AgentOpcodes.cs`; sihirli sayı kullanılmaz.
- Yeni sunucu paketi → ilgili `AgentPacketHandler.<Alan>.cs` dosyasına `Handle…` metodu + `Handle` içindeki switch'e bir `case`.
  Saf (durumsuz) bayt okuma mantığı `SpawnParser` / `ItemParser` gibi `internal static` ayrıştırıcılara gider.
- Yeni bot özelliği → `Modules/` altında `IBotModule` uygulayan sınıf, `MainForm` kurucusunda `_engine.RegisterModule`.
- Ayar sınıflarında özellik adları değiştirilmez (mevcut `settings.json` / profiller yüklenmeye devam etmeli).
- Ortak derleme ayarları `Directory.Build.props` içindedir (Nullable, ImplicitUsings, TreatWarningsAsErrors); SDK `global.json` ile sabitlenir.
- Sürüm anahtarı: `-p:Edition=NoTargetSupport` → `NO_TARGET_SUPPORT`; `Pages/MainForm.TargetBotPage.cs` ve `Pages/MainForm.TargetSupportPage.cs` derlemeden çıkarılır, ilgili satırlar `#if !NO_TARGET_SUPPORT` içindedir.
- Client → sunucu paketini tutma/değiştirme: `Network/IClientPacketInterceptor` (`ProxySession` tutma sürerken sonraki client paketlerini sırayla bekletir). Akıllı hedefleme `Modules/Targeting/` altındadır (`EnemyRules`, `TargetCandidateEngine`, `SmartTargetKeyInterceptor`, `SmartTargetController`).
- Logo: `Ui/AppIcon.cs` gömülü `app.ico` karelerinden çizer (sidebar, Hakkında, form, tepsi, diyaloglar).

## Paketleme (Setup / Update)

`src/ProjectNatanz.Installer` küçük bir WinExe'dir (ek NuGet yok): `ProjectNatanz.exe` ve `settings.default.json` gömülü kaynak olarak eklenir.
`-p:Mode=Setup|Update` çıktı adını (`ProjectNatanz_Setup.exe` / `ProjectNatanz_Update.exe`) ve davranışı belirler; `-p:PayloadDir=<klasör>` yük dosyalarının (depo dışı) klasörüdür.
Update mevcut kurulumu kısayollardan ve `%LOCALAPPDATA%` klasörlerinden bulur; `settings.json`, `profiles\` ve `backup\` asla değiştirilmez.
Test için `NATANZ_INSTALLER_SANDBOX=<klasör>` tüm yolları o klasöre taşır (süreç kapatma, açılış ve mesaj kutusu kapalı).
Sürüm paketleri `skilldata_enc.key` klasördeyken derlenir (anahtar gömülür); dosya git-ignore'dadır, depoya asla eklenmez.
