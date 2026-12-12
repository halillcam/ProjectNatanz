# Project Natanz

[English](README.md) · **Türkçe**

**Silkroad Online (vSRO 1.188 / ExSRO) private server'ları için açık kaynak oyuncu yardımcısı / botu** — C# .NET 8, WinForms, proxy tabanlı. MIT lisanslı.

Project Natanz, `sro_client.exe` ile oyun sunucusu arasında yerel bir proxy olarak durur, oyun protokolünü çözer; pot, kasılma, eşya toplama, parti komutları, res ve akıllı rakip hedef alma gibi işleri otomatikleştirir. İstemci sürecine hiç dokunmaz.

## İndir

Son sürüm: **v2.2.8** — [sürüm sayfası](https://github.com/halillcam/ProjectNatanz/releases/tag/v2.2.8) · [tüm sürümler](https://github.com/halillcam/ProjectNatanz/releases)

| Sürüm | Sıfır kurulum | Mevcut kurulumu güncelle |
|---|---|---|
| **Full (Tam)** | [⬇ Full Setup](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_Full_Setup_v2.2.8.zip) | [⬇ Full Update](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_Full_Update_v2.2.8.zip) |
| **NoTS** (Target Support'suz) | [⬇ NoTS Setup](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_NoTS_Setup_v2.2.8.zip) | [⬇ NoTS Update](https://github.com/halillcam/ProjectNatanz/releases/download/v2.2.8/ProjectNatanz_NoTS_Update_v2.2.8.zip) |

- **Full (Tam):** Tüm özellikler; **Target Support** (Akıllı Target Enemy tuşu) ve **Target Bot** (master tabanlı hedef alma) sayfaları dahil.
- **NoTS:** Aynı bot, ama **Target Support ve Target Bot olmadan**: hedef alma sayfaları ve kısayol tuşu yok, GM radarındaki "Target Support'u durdur" seçeneği gizli. Geri kalan her şey (koruma, saldırı, toplama, parti CMD, otomatik res, uyarılar, sohbet…) birebir aynı.
- **Setup:** İlk kurulum; `%LOCALAPPDATA%\ProjectNatanz` klasörüne kurar, masaüstüne kısayol koyar.
- **Update:** Mevcut kurulumu bulur, yalnızca programı değiştirir; `settings.json` ve `profiles\` korunur. Update paketiyle Full ve NoTS arasında geçiş yapabilirsin; ayarların aynı kalır.

Zip'i aç, içindeki `.exe` dosyasını çalıştır. Programı yönetici olarak çalıştır. v2.2.6'dan itibaren bot yeni sürümü kendisi kontrol eder, sana sorar ve kendini günceller.

## Sorumluluk reddi

- Yalnızca **kendi hesabında** ve **sunucu yöneticisinin bot kullanımına izin verdiği** sunucularda kullan. Birçok sunucuda bot yasaktır ve ban sebebidir.
- Yazılım "olduğu gibi" sunulur (bkz. [LICENSE](LICENSE)); kullanımdan doğacak sonuçlar kullanıcıya aittir.
- Bu proje anti-cheat atlatmaya yönelik değildir ve böyle bir özellik içermez. Oyun istemcisine kod enjekte etmez, istemci dosyalarını yamalamaz. (İsteğe bağlı "Fake Game Console" yalnızca `Media.pk2` içindeki bir arayüz satırını değiştirir ve geri alınabilir.)

## Özellikler

| Sayfa | İçerik |
|---|---|
| Panel | HP/MP/Berserk, seviye, SP, altın, konum + bölge adı, öldürülen mob, bot / client / oyunda geçen süre |
| Bağlantı | Client yolunu seçince gateway/domain/port'u `Media.pk2`'den otomatik doldurma, hosts / portproxy yönlendirmesi, paket kaydı, çökme veya kopmadan sonra isteğe bağlı oto giriş |
| Koruma | Çantadaki gerçek potlardan HP/MP/Vigor seçimi, pill, gecikme ve rastgele sapma |
| Kasılma & Saldırı | Alan merkezi + yarıçap, alandaki tüm moblara kesintisiz saldırı (Party/Unique filtresi), skill/buff rotasyonu, el yakma, Berserk kuralları, alana dönüş için yol kaydı |
| Unique | Aramalı unique listesi, sunucu duyurusunda veya görüş mesafesine girince alarm, kendi skill ve el yakmasıyla unique saldırısı |
| Toplama | CH / EU silah, zırh ve aksesuar grupları (her birinde derece ve SOS / SOM / SUN), tablet, taş, elixir, altın, eşya alarmı, pet veya karakterle toplama, şehir/banka/tamir döngüsü (deneysel) |
| Parti & CMD | Sohbetten komut (trace/move/stop/sit/return), komutan listesi |
| Otomatik Res | Parti üyelerinden hangilerini resleyeceğini seçme, menzile yaklaşıp res atma |
| Target Support | Akıllı Target Enemy tuşu: rakip takım, korumada olmayan, buff'sız ve düşük canlı rakibi seçer |
| Target Bot | Master tabanlı hedef alma (1. ve 2. master), hotkey |
| Sohbet | Oyun içi sohbet: All / PM / Party / Global / Guild / Union / Duyuru / Unique filtreleri, arama |
| Ses & Uyarılar | Oyuncu saldırısı, GM radarı, ölüm uyarısı, değiştirilebilen gömülü sesler, ana ses seviyesi |
| Ekstra | Kale Kalbi / Unique otomatik seçimi, Fake Game Console |

Ayarlar `settings.json` ve karakter başına `profiles/<karakter>.json` dosyalarına otomatik kaydedilir. Arayüz Türkçe, İngilizce ve Arapça (sağdan sola) olarak kullanılabilir.

## Nasıl çalışır?

```
sro_client.exe  ⇄  Project Natanz (yerel proxy 7001 / 16001)  ⇄  oyun sunucusu
```

Bot istemciye hiçbir şey enjekte etmez; ağ trafiğinin arasında durur, paketleri çözer ve gerektiğinde kendi paketlerini ekler. `Media.pk2` (eşya, mob, skill, isimler) client klasöründen salt okunur kullanılır.

## Kurulum ve kullanım

1. [Releases](../../releases) sayfasından son sürümü indir. **Setup** sıfır kurulum, **Update** mevcut kurulumu günceller (ayarlarına dokunmaz). **NoTS** paketleri Target Support'suz sürümdür.
2. Zip'i aç, içindeki `.exe` dosyasını çalıştır. Programı **yönetici olarak** çalıştır (hosts yönlendirmesi için gerekli).
3. **Bağlantı** sayfasında `sro_client.exe` yolunu seç; gateway bilgileri otomatik dolar, gerekirse elle düzelt.
4. **Client Başlat** ile client'ı aç, oyunda giriş yap, ayarları yap, **Botu Başlat**'a bas.

Koruma, Parti CMD, Otomatik Res, GM radarı ve Ekstra, Botu Başlat'tan bağımsız olarak oyuna bağlı olduğun sürece çalışır.

## Derleme

Gereksinimler: Windows, .NET SDK 8 (`global.json`).

```powershell
dotnet build ProjectNatanz.sln
# Tek dosya yayın:
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/publish
# Target Support'suz sürüm:
dotnet publish src/ProjectNatanz.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:Edition=NoTargetSupport -o dist/publish_nots
```

**Şifreli skill tabloları:** Bazı sunucular `skilldata_*enc.txt` dosyalarını şifreler. Çözme anahtarı oyun verisinden türetildiği için depoda yer almaz. Anahtarı `src/ProjectNatanz.Core/Data/skilldata_enc.key` olarak koyarsan derleme sırasında gömülür; yoksa bot yine çalışır, yalnızca bu tablolarda bulunan skiller (ör. ExSRO'daki bazı Res skilleri) otomatik tanınmaz.

## Kod yapısı

- `src/ProjectNatanz.Core` — proxy, protokol ayrıştırma, oyun durumu, `Media.pk2` verisi, bot modülleri, ayarlar (arayüz bağımlılığı yok).
- `src/ProjectNatanz.App` — WinForms arayüzü; sayfa başına bir dosya (`Pages/`), özel çizilmiş kontroller (`Ui/`), metinler `Strings*.cs`.
- Ayrıntı ve kurallar: [docs/architecture.md](docs/architecture.md).

## Katkı

Hata bildirimi ve pull request'ler açıktır. Kurallar: davranışı değiştirmeyen düzenlemeler ayrı commit olsun; `dotnet build` 0 uyarı / 0 hata vermeli (uyarılar hata sayılır); metinleri doğrudan koda değil `Strings` dosyalarına yaz. Anti-cheat atlatmaya yönelik katkılar kabul edilmez.

## Nasıl geliştirildi

Bu proje yapay zeka modelleri — **Claude Opus 5.5** ve **Gemini 4 Neon** — yardımıyla geliştirildi. Mimari ve tüm tasarım kararları tamamen **DeveloperNatanz** tarafından tasarlandı.

## Lisans

[MIT](LICENSE) © 2026 DeveloperNatanz

Arayüz ikonları: [Tabler Icons](https://tabler.io/icons) (MIT) — bkz. [docs/THIRD_PARTY.md](docs/THIRD_PARTY.md).
