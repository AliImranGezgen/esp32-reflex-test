# Pilot Reflex Challenge | ESP32 Reflex Test

ESP32 tabanlı, fiziksel butonla insan tepki süresini ölçen ve sonuçları masaüstü uygulaması üzerinden yöneten bir gömülü sistem projesi.

Van Yüzüncü Yıl Üniversitesi Havacılık Topluluğu etkinliklerinde kullanılmak üzere geliştirilen sistem; elektronik donanımı, gerçek zamanlı firmware'i, C# / Avalonia masaüstü uygulamasını ve 3D baskı muhafazasını bir araya getirir.

## Özellikler

- Beş LED ile rastgele hazırlık animasyonu ve eş zamanlı başlangıç sinyali.
- GPIO kesmesi ile mikrosaniye çözünürlüğünde tepki süresi ölçümü.
- Erken basış, süre aşımı ve basılı kalan buton kontrolü.
- 16×2 I2C LCD üzerinde ölçüm sonucu.
- USB seri port üzerinden JSON tabanlı haberleşme.
- Her yarışmacı için üç geçerli deneme ve en hızlı sonucun belirlenmesi.
- ClosedXML ile otomatik, günlük Excel (`.xlsx`) kaydı.
- Ayrı pencerede canlı Top 10 skor tablosu ve tam ekran gösterim.
- Heartbeat, bağlantı kaybı tespiti ve yeniden bağlantı sonrasında devam edebilme.
- İki parçalı, 3D yazıcı ile üretilebilir düz kasa tasarımı.

## Sistem mimarisi

```mermaid
flowchart LR
    A[LED ve buton] <--> B[ESP32 firmware]
    B --> C[16x2 I2C LCD]
    B <-->|USB Serial / JSON| D[C# Avalonia]
    D --> E[Excel kayıt sistemi]
    D --> F[Canlı Top 10 ekranı]
```

ESP32, LED kontrolü ve zaman ölçümünü gerçekleştirir. Masaüstü uygulaması yarışmacı yönetimini, oturum eşleştirmesini, kayıtları ve sıralamayı üstlenir. Ölçüm bilgisayarın zamanlayıcısına veya USB gecikmesine bağlı değildir; gerçek ölçüm doğruluğu ayrıca kalibrasyon gerektirir.

## Depo yapısı

```text
esp32-reflex-test/
├── 3DBoxPrint/      # Kasa modelleri ve 3D baskı dosyaları
├── application/    # C# / Avalonia masaüstü uygulaması
├── esp32code/      # ESP32 Arduino firmware'i
├── .gitignore
└── README.md
```

## Teknolojiler

| Katman | Teknoloji |
| --- | --- |
| Mikrodenetleyici | ESP32 (ESP32-D0WD-V3) |
| Firmware | C++ / Arduino Framework |
| Zaman ölçümü | GPIO interrupt, `esp_timer_get_time()` |
| Masaüstü uygulaması | C# / .NET / Avalonia UI |
| Seri haberleşme | `System.IO.Ports`, 115200 baud |
| Veri formatı | JSON (`System.Text.Json`) |
| Kalıcı kayıt | ClosedXML / Excel |
| Mekanik tasarım | OpenSCAD, STL, FDM 3D baskı |

## Donanım

| Bileşen | Adet |
| --- | ---: |
| ESP32 geliştirme kartı | 1 |
| LED | 5 |
| LED akım sınırlama direnci | 5 |
| Anlık basmalı buton | 1 |
| 10 kΩ pull-down direnci | 1 |
| LCD1602 ve I2C adaptörü | 1 |
| Delikli pertinaks (150 × 100 mm) | 1 |
| USB veri kablosu | 1 |
| 3D baskı muhafazası | 1 takım |
| Bağlantı kabloları | İhtiyaç kadar |

### GPIO bağlantıları

| Bileşen | ESP32 pini |
| --- | --- |
| LED 1 | GPIO13 |
| LED 2 | GPIO14 |
| LED 3 | GPIO27 |
| LED 4 | GPIO26 |
| LED 5 | GPIO25 |
| Buton | GPIO32 |
| LCD SDA | GPIO21 |
| LCD SCL | GPIO22 |
| LCD I2C adresi | `0x27` |

LED'ler aktif HIGH mantığında, her biri ayrı seri dirençle bağlanır. Tüm bileşenler ortak GND kullanır.

### Buton bağlantısı — Active HIGH

```text
3.3V ── BUTON ──┬── GPIO32
                │
              10 kΩ
                │
               GND
```

- Buton serbest: `LOW`.
- Buton basılı: `HIGH`.
- Kesme tetikleme yönü: `RISING`.
- Firmware pin modu: `INPUT_PULLDOWN`.

> [!WARNING]
> ESP32 GPIO pinleri 5 V toleranslı değildir. LCD modülünün besleme gereksinimini doğrulayın. 5 V ile beslenen I2C adaptörünün SDA/SCL hatları 5 V'a çekiliyorsa uygun çift yönlü lojik seviye dönüştürücü kullanın. Lehimleme ve süreklilik ölçümlerinden önce enerjiyi kesin.

## Kurulum ve çalıştırma

### 1. Depoyu klonlayın

```bash
git clone https://github.com/AliImranGezgen/esp32-reflex-test.git
cd esp32-reflex-test
```

### 2. ESP32 firmware'i

1. Arduino IDE'yi ve ESP32 kart desteğini kurun.
2. `LiquidCrystal_I2C` kütüphanesini kurun.
3. `esp32code/` klasöründeki `.ino` dosyasını Arduino IDE'de açın.
4. Kart olarak donanımınıza uygun ESP32 geliştirme kartını seçin (mevcut prototipte ESP32 Dev Module).
5. USB seri portu seçip firmware'i yükleyin.
6. Serial Monitor üzerinden 115200 baud hızında `PING` komutunu göndererek `PONG` cevabını doğrulayın. Satır sonu olarak Newline veya Both NL & CR seçin.
7. Masaüstü uygulamasına geçmeden önce Serial Monitor'ü kapatın. Aynı seri portu iki uygulama eş zamanlı kullanmamalıdır.

### 3. Masaüstü uygulaması

Projenin `.csproj` dosyasındaki hedef framework ile uyumlu .NET SDK gereklidir. Geliştirme sırasında .NET 10 kullanılmıştır.

```bash
cd application
# .csproj bu klasördeyse:
dotnet restore
dotnet build
dotnet run
```

`.csproj` bir alt klasörde bulunuyorsa o klasöre geçerek aynı komutları çalıştırın veya `dotnet run --project <csproj-yolu>` kullanın. NuGet paketleri proje dosyasında tanımlıysa `dotnet restore` ile otomatik yüklenir.

Uygulama açıldığında ESP32 seri portunu seçin ve **Bağlan** düğmesine basın. macOS üzerinde port genellikle `/dev/cu.usbserial-*`, Windows üzerinde `COM*` biçimindedir.

### 4. 3D baskı ve montaj

`3DBoxPrint/` klasöründeki modelleri Bambu Studio veya uyumlu bir dilimleyicide açın. Düzenlenebilir OpenSCAD kaynağı mevcutsa ölçüleri kartınıza göre uyarlayabilirsiniz.

- Kasa düz ve iki parçalıdır; alt hazne lehimleri ve kabloları korur.
- Üst kapakta LCD, LED ve buton erişim açıklıkları bulunur.
- ESP32 kapak altında kalır; USB bağlantısı erişilebilir durumdadır.
- Alt kart boşluğu tasarım hedefi 7,5 mm'dir.
- Önce ince prova şablonunu basarak bileşen açıklıklarını kontrol edin. Kabloların sıkışmadığından ve butonun rahat çalıştığından emin olun.

Başlangıç baskı ayarları: PLA/PLA+, 0,4 mm nozzle, 0,20 mm katman yüksekliği, 4 duvar ve %15 dolgu. Kesin ayarlar modele ve yazıcıya göre değişebilir.

## Ölçüm algoritması

1. Hazırlık aşamasında 3–7 saniye boyunca rastgele LED kombinasyonları gösterilir.
2. Beş LED aynı anda yanarak ölçümü başlatır.
3. Butona basıldığında GPIO kesmesi tetiklenir ve geçen süre hesaplanır.
4. Hazırlık sırasında basış `FALSE_START`, 2 saniye içinde basılmaması `TIMEOUT` sonucunu üretir.
5. Geçerli ölçüm LCD'ye ve USB seri port üzerinden bilgisayara gönderilir.

## Seri haberleşme protokolü

Baud rate: **115200**. Komut ve yanıtlar satır sonu (`\n`) ile ayrılır.

| Komut | Açıklama | Yanıt olayı |
| --- | --- | --- |
| `PING` | Bağlantıyı doğrula | `PONG` |
| `STATUS` | Cihaz durumunu sorgula | `STATUS` |
| `START 1` | Pozitif oturum ID'si ile ölçüm başlat | `STARTED`, ardından `RESULT` |
| `RESET` | Cihazı boşta durumuna getir | `READY` |

Örnek geçerli sonuç:

```json
{"event":"RESULT","session_id":1,"status":"VALID","reaction_us":245218,"reaction_ms":245.218}
```

Diğer sonuçlar: `FALSE_START`, `TIMEOUT`. Hata kodlarına `BUTTON_HELD`, `BUSY`, `INVALID_SESSION`, `UNKNOWN_COMMAND` ve `COMMAND_TOO_LONG` dahildir.

Masaüstü uygulaması yaklaşık 2 saniyede bir heartbeat gönderir. Bağlantı için 6 saniye, ölçüm cevabı için 12 saniye ve RESET cevabı için 3 saniye zaman aşımı hedeflenir. Bağlantı kesildiğinde tamamlanmış geçerli denemeler uygulama açık kaldığı sürece RAM'de korunur.

## Yarışma kuralları ve veri kaydı

- Her katılım üç geçerli denemeden oluşur.
- En hızlı geçerli deneme nihai skordur.
- Erken basış veya zaman aşımı deneme hakkından düşmez.
- Tekrar katılım serbesttir. Sıralamada aynı ad-soyad için yalnızca en iyi derece kullanılır.
- Eşit skorda en iyi süreyi önce elde eden yarışmacı öne geçer.
- Üç geçerli deneme tamamlanınca tüm denemeler ve en iyi sonuç Excel'e kaydedilir.

Uygulama, kullanıcının Belgeler klasöründe `PilotReflexChallenge/Reflex_YYYY-MM-DD.xlsx` biçiminde günlük kayıt oluşturur. Microsoft Excel'in kurulu olması gerekmez. Canlı skor ekranı ilk ad ve soyad baş harfini gösterirken yönetim paneli tam ad-soyad bilgilerini kullanır.

> Yarışmacı bilgileri kişisel veridir. Gerçek Excel kayıtlarını veya kişisel veriler içeren ekran görüntülerini public GitHub deposuna yüklemeyin.

## Proje durumu ve sınırlamalar

Temel firmware, masaüstü uygulaması, Excel kaydı, üç denemeli yarışma mantığı, canlı skor ekranı ve bağlantı kurtarma işlevleri prototip üzerinde test edilmiştir. Pertinaks montajı gerçekleştirilmiş, kasa için prova baskısı yapılmıştır.

- Mikrosaniye çözünürlüğü, mikrosaniye ölçüm doğruluğu garantisi değildir.
- Aynı ad ve soyada sahip farklı yarışmacılar mevcut eşleştirme yaklaşımında ayırt edilemez.
- Tamamlanmamış katılım, uygulamanın beklenmedik kapanması durumunda kaybolabilir.
- USB bağlantısı yeniden kurulduğunda manuel bağlantı gerekebilir.
- Kasanın nihai fiziksel uyumu, uzun süreli dayanıklılık ve tüm işletim sistemlerindeki çalışma henüz kapsamlı olarak doğrulanmamıştır.

## Geliştirici

**Ali İmran Gezgen**  
Bilgisayar Mühendisliği — Van Yüzüncü Yıl Üniversitesi  
[GitHub](https://github.com/AliImranGezgen)

## Lisans

Bu depo için lisans bilgisi henüz belirtilmemiştir. Deponun herkese açık olması, kaynak kodun sınırsız kullanım veya yeniden dağıtım izni verildiği anlamına gelmez.
