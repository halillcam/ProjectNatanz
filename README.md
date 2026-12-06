# Project Natanz

**Silkroad Online (vSRO 1.188 / ExSRO) private server oyuncu yardımcısı / botu** — C# .NET 8, WinForms, proxy tabanlı. Açık kaynak (MIT).

> **EN:** Project Natanz is an open-source player-assist bot for Silkroad Online private servers. It sits as a local proxy between `sro_client.exe` and the server, decodes the game protocol and automates potions, hunting, pickup, party commands, resurrection and smart enemy targeting. It never touches the client process. English UI is available (TR / EN / AR). See [Build](#derleme) and [License](#lisans).

## Sorumluluk reddi

- Yalnızca **kendi hesabında** ve **sunucu yöneticisinin bot kullanımına izin verdiği** sunucularda kullan. Çoğu sunucuda bot kullanımı kurallara aykırıdır ve ban sebebidir.
- Yazılım "olduğu gibi" sunulur (bkz. [LICENSE](LICENSE)); kullanımdan doğacak sonuçlar kullanıcıya aittir.
- Bu proje anti-cheat atlatmaya yönelik değildir ve böyle bir özellik içermez. Oyun istemcisine kod enjekte etmez, istemci dosyalarını yamalamaz (isteğe bağlı "Fake Game Console" yalnızca `Media.pk2` içindeki bir arayüz satırını değiştirir ve geri alınabilir).

## Özellikler

| Sayfa | İçerik |
|---|---|
| Panel | HP/MP/Berserk, seviye, SP, altın, konum + bölge adı, öldürülen mob, bot / client / oyunda geçen süre |
| Bağlantı | Client yolu seçince gateway/domain/port'u `Media.pk2`'den otomatik doldurma, hosts / portproxy yönlendirmesi, paket kaydı |
| Koruma | Çantadaki gerçek potlardan HP/MP/Vigor seçimi, pill, gecikme ve rastgele sapma |
| Kasılma & Saldırı | Alan merkezi + yarıçap, alandaki tüm moblara kesintisiz saldırı (Party/Unique filtresi), skill/buff rotasyonu, el yakma, Berserk kuralları |
| Toplama | SOX, derece, tablet/elixir/altın filtreleri, pet veya karakterle toplama, şehir/banka/tamir döngüsü (deneysel) |
| Parti & CMD | Sohbetten komut (trace/move/stop/sit/return), komutan listesi |
| Otomatik Res | Parti üyelerinden hangilerini resleyeceğini seçme, menzile yaklaşıp res atma |
| Target Support | Akıllı Target Enemy tuşu: rakip takım, korumada olmayan, buff'sız ve düşük canlı rakibi seçer |
| Target Bot | Master tabanlı hedef alma (1. ve 2. master), hotkey |
| Sohbet | Oyun içi sohbet: All / PM / Party / Global / Guild / Union filtreleri |
| Ses & Uyarılar | Oyuncu saldırısı, GM radarı, Unique ve ölüm uyarısı, ana ses seviyesi |
| Ekstra | Kale Kalbi / Unique otomatik seçimi, Fake Game Console |

Ayarlar `settings.json` ve karakter başına `profiles/<karakter>.json` dosyalarına otomatik kaydedilir.

## Nasıl çalışır?

```
sro_client.exe  ⇄  Project Natanz (yerel proxy 7001 / 16001)  ⇄  oyun sunucusu
```

Bot istemciye hiçbir şey enjekte etmez; ağ trafiğinin arasında durur, paketleri çözer ve gerektiğinde kendi paketlerini ekler. `Media.pk2` (eşya, mob, skill, isimler) client klasöründen salt okunur kullanılır.

## Kurulum ve kullanım

1. [Releases](../../releases) sayfasından son sürümü indir. **Setup** sıfır kurulum, **Update** mevcut kurulumu günceller (ayarlarına dokunmaz). **NoTS** paketleri Target Support'suz sürümdür.
2. Programı **yönetici olarak** çalıştır (hosts yönlendirmesi için gerekli).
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

## Lisans

[MIT](LICENSE) © 2026 halillcam
