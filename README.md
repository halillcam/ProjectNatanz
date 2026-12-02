# Project Natanz

Silkroad Online (vSRO 1.188 / ExSRO) private server botu. C# .NET 8 WinForms, proxy tabanlı.
Uygulama adı: **Project Natanz** (`ProjectNatanz.exe`), v2.2.

## Çalıştırma

- Kendi bilgisayarında: `dist\publish_v2\ProjectNatanz.exe`
  (`settings.json` ve `profiles\` aynı klasörde tutulur).
- Kurulu sistemde: Masaüstündeki **Project Natanz** kısayolu (`%LOCALAPPDATA%\ProjectNatanz` veya eski kurulum klasörü).
- Program yönetici izniyle açılır (hosts yönlendirmesi için gerekli).

İlk kullanım:
1. **Silkroad Bağlantısı** sayfasında `sro_client.exe` yolunu, Gateway IP/Port ve Domain bilgisini gir.
2. **Client Başlat** ile client'ı aç, oyunda ID/PW ile giriş yap.
3. Ayarları yap, **Botu Başlat**'a bas.

Koruma (pot/pill), Parti CMD, Otomatik Res ve GM radarı **Botu Başlat'tan bağımsız** çalışır;
oyuna bağlı olduğun sürece aktiftir (her birinin kendi aç/kapa kutusu vardır).
Botu Başlat/Durdur yalnızca Saldırı, Toplama, Target Support, Şehir Döngüsü ve Ekstra'yı yönetir.

## Arayüz (phBot düzeni)

Daraltılabilir sol menü + üst durum çubuğu + sağ içerik + altta filtreli log ve butonlar
(Client Başlat, Botu Başlat, Client Kapat, Botu Durdur, Client Gizle, Şehre Dön, Ayarları Kaydet).
Tamamen özel çizilmiş koyu tema (turkuaz vurgu), metinler `Strings.cs` içinde (lokalizasyona hazır).

| Sayfa | İçerik |
|---|---|
| İstatistikler & Durum | HP/MP/Berserk barları, seviye, SP, altın, pozisyon, öldürülen mob, bottaki süre, client açık süre, oyunda geçen süre |
| Silkroad Bağlantısı | Client yolu, Gateway, Domain/hosts, portproxy, port izleme, çıkışta takılan client'ı kapatma |
| Koruma | Çantadaki gerçek potlardan HP/MP/Vigor seçimi, Vigor için ayrı HP/MP kutuları, pill, gecikmeler |
| Kasılma & Saldırı | Alan merkezi + yarıçap, alandaki tüm moblara saldırı (Party/Unique filtresi), açık skillerden "Bu Skili Kullan" (yeşil = kullanılıyor), buff rotasyonu, El Yakma (Imbue), Berserk Evet/Hayır |
| Toplama Filtresi | SOS/SOM/SUN, 1D–13D, tablet, elixir, altın, ok, quest; pet/karakter ile toplama; şehir/banka/tamir döngüsü (deneysel) |
| Parti & CMD | Çevredeki oyuncular, parti, CMD komutanları (çift tık / Delete = sil), Trace, Otomatik Res |
| Target Support | 1. ve 2. (yedek) Target Master, sadece oyuncu, hotkey, gecikme/menzil |
| Ses & Uyarılar | Master ses, oyuncu saldırısı, GM radarı (watchlist / whitelist), Unique ve ölüm uyarısı |
| Sohbet | Oyun içi sohbet: All / PM / Party / Global / Guild / Union filtreleri, arama |
| Ekstra | Kale Kalbi ve Unique otomatik hedefleme (Botu Başlat'tan bağımsız), Fake Game Console |
| Ayarlar & Hakkında | Dil, menü, dosya yolları, sürüm bilgisi |

## Teknik notlar

- `Media.pk2` client klasöründen okunur (eşya, mob, skill, isimler).
- Şifreli `skilldata_*enc.txt` dosyaları çözülür: `enc = düz + anahtar[i % 82665] (mod 256)`.
  Anahtar `src/ProjectNatanz.Core/Game/skilldata_enc.key` olarak gömülüdür.
  ExSRO'daki Godly Rebirth Art (8380–8383) gibi skiller yalnızca bu dosyalardadır.
- Saldırı mBot tarzıdır: sunucu skill yanıtı (0xB070) gelince sıradaki hazır skill gönderilir.
- Ağ denetimi: client'ın yerel proxy dışında kurduğu bağlantılar logda
  `[AĞ DENETİMİ] İstemci harici bir adrese bağlandı: IP:PORT` olarak gösterilir.

- Fake Game Console: `Media.pk2 → resinfo\ginterface.txt` içinde `GDR_GAMEGUIDE:CIFGameGuide` ⇄ `CIFConsole`.
  Dosya boyutu korunur (boş satırla doldurulur), kapatınca orijinal birebir geri gelir; client kapalıyken uygulanır.

## Kod yapısı

- `src/ProjectNatanz.Core`: proxy, protokol ayrıştırma, oyun durumu, Media.pk2 verisi, bot modülleri, ayarlar (UI bağımlılığı yok).
- `src/ProjectNatanz.App`: WinForms arayüzü; sayfa başına bir dosya (`Pages/`), özel kontroller (`Ui/`).
- Ayrıntı ve kurallar: [docs/architecture.md](docs/architecture.md).

## Derleme ve güncelleme paketi

```powershell
dotnet build ProjectNatanz.sln
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/publish_v2
iexpress /N /Q dist\setup\ProjectNatanz_Setup.sed
iexpress /N /Q dist\setup\ProjectNatanz_Update.sed
```

`dist\ProjectNatanz_Setup.exe` sıfır kurulum yapar (`%LOCALAPPDATA%\ProjectNatanz`).
`dist\ProjectNatanz_Update.exe` mevcut kurulumu (eski CapCut Video Capture / NetBot kurulumları dahil) bulur, yalnızca exe'yi değiştirir ve kısayolu yeniler;
`settings.json` ve `profiles\` klasörüne dokunmaz.

### Target Support'suz sürüm (TS'siz)

`-p:Edition=NoTargetSupport` ile derlenir (`NO_TARGET_SUPPORT` sabiti): Target Support sayfası, modülü ve kısayol kancası
hiç oluşturulmaz, GM radarındaki "Target Support'u durdur" seçeneği gizlenir. Hakkında'daki sürüm metni iki sürümde de aynıdır (`v2.2`).
Ayar dosyası aynıdır (TargetSupport bölümü dosyada kalır, kullanılmaz). Varsayılan derleme tam sürümdür.

```powershell
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:Edition=NoTargetSupport -o dist/publish_nots
iexpress /N /Q dist\setup\ProjectNatanz_NoTS_Setup.sed
iexpress /N /Q dist\setup\ProjectNatanz_NoTS_Update.sed
```

TS'siz paketler aynı `install.cmd` / `update.cmd` betiklerini kullanır, yani aynı kurulum klasörüne (`%LOCALAPPDATA%\ProjectNatanz`) kurulur.
