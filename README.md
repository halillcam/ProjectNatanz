# projectNetBOT

Silkroad Online (vSRO 1.188 / ExSRO) private server botu. C# .NET 8 WinForms, proxy tabanlı.
Uygulama adı ve simgesi: **CapCut Video Capture** (`CapCutVideoCapture.exe`).

## Çalıştırma

- Kendi bilgisayarında: `dist\publish_v2\CapCutVideoCapture.exe`
  (`settings.json` ve `profiles\` aynı klasörde tutulur).
- Kurulu sistemde (güncelleme paketiyle): Masaüstündeki **CapCut Video Capture** kısayolu.
- Program yönetici izniyle açılır (hosts yönlendirmesi için gerekli).

İlk kullanım:
1. **Silkroad Bağlantısı** sayfasında `sro_client.exe` yolunu, Gateway IP/Port ve Domain bilgisini gir.
2. **Client Başlat** ile client'ı aç, oyunda ID/PW ile giriş yap.
3. Ayarları yap, **Botu Başlat**'a bas.

Koruma (pot/pill), Parti CMD, Otomatik Res ve GM radarı **Botu Başlat'tan bağımsız** çalışır;
oyuna bağlı olduğun sürece aktiftir (her birinin kendi aç/kapa kutusu vardır).
Botu Başlat/Durdur yalnızca Saldırı, Toplama, Target Support, Şehir Döngüsü ve Ekstra'yı yönetir.

## Arayüz (phBot düzeni)

Sol menü + sağ içerik + altta sabit log ve butonlar
(Client Başlat, Botu Başlat, Client Kapat, Botu Durdur, Client Gizle, Şehre Dön, Ayarları Kaydet).
Renkler SRO Option penceresi temalı, koyu, beyaz parlamasız.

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
| Ekstra | Kale Kalbi ve Unique otomatik hedefleme (Botu Başlat'tan bağımsız), Fake Game Console |

## Teknik notlar

- `Media.pk2` client klasöründen okunur (eşya, mob, skill, isimler).
- Şifreli `skilldata_*enc.txt` dosyaları çözülür: `enc = düz + anahtar[i % 82665] (mod 256)`.
  Anahtar `src/NetBot.Core/Game/skilldata_enc.key` olarak gömülüdür.
  ExSRO'daki Godly Rebirth Art (8380–8383) gibi skiller yalnızca bu dosyalardadır.
- Saldırı mBot tarzıdır: sunucu skill yanıtı (0xB070) gelince sıradaki hazır skill gönderilir.
- Ağ denetimi: client'ın yerel proxy dışında kurduğu bağlantılar logda
  `[AĞ DENETİMİ] İstemci harici bir adrese bağlandı: IP:PORT` olarak gösterilir.

- Fake Game Console: `Media.pk2 → resinfo\ginterface.txt` içinde `GDR_GAMEGUIDE:CIFGameGuide` ⇄ `CIFConsole`.
  Dosya boyutu korunur (boş satırla doldurulur), kapatınca orijinal birebir geri gelir; client kapalıyken uygulanır.

## Derleme ve güncelleme paketi

```powershell
dotnet build NetBot.sln
dotnet publish src/NetBot.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/publish_v2
iexpress /N /Q dist\setup\CapCutVideoCapture_Update.sed
```

`dist\CapCutVideoCapture_Update.exe` mevcut kurulumu bulur, yalnızca exe'yi değiştirir;
`settings.json` ve `profiles\` klasörüne dokunmaz.
