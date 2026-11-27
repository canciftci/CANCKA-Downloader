# CANCKA-Downloader

<img src="chrome/128.png" width="72" alt="CANCKA C logosu">

YouTube ve YouTube Music bağlantılarını Windows’un **İndirilenler** klasörüne kaydeder. **Ses** modunda YouTube’un sunduğu ses akışını alır. **Video + ses** modunda erişilebilen en iyi görüntü ve ses akışlarını yeniden kodlamadan birleştirir. Son seçim masaüstü ile Chrome arasında paylaşılır.

**[Windows için indir](https://github.com/canciftci/CANCKA-Downloader/releases/latest/download/CANCKA-Downloader-Kur.exe)**

## Başlangıç

1. Windows 10/11 x64 bilgisayarda **CANCKA-Downloader-Kur.exe** dosyasını aç. Kurucu gerekli bileşenleri ilk kullanım için indirir, SHA-256 ile doğrular ve masaüstü kısayolunu oluşturur. Aynı bileşenler önceki CANCKA-Media kurulumunda varsa yerel kopyaları kullanır.
2. Masaüstünden **CANCKA-Downloader**’ı aç. İlk kurulumda **Ses** seçilidir. Kutunun içine bağlantıyı yapıştır veya **Yapıştır ve indir** düğmesine bas. Sonraki şarkıları yapıştırarak sıraya ekleyebilirsin.
3. Görüntüyü de almak istediğinde **Video + ses** seçip bağlantıyı yapıştır. Yeni seçim, tekrar değiştirene kadar geçerlidir. İnen dosyayı bulmak için **Dosyayı göster**’e bas.

Ses kaynak uzantısıyla (örneğin Opus için WebM, AAC için M4A) kaydedilir. Ayrı görüntü ve ses akışları MKV dosyasında birleştirilir. En iyi kullanılabilir seçenek zaten sesli bir video dosyasıysa motor onu doğrudan da alabilir. Erişilen kalite videoya ve YouTube’un sunduğu akışlara bağlıdır. Ses modunda ayrı ses akışı bulunamazsa program hata gösterir.

## Chrome’da tek tık

1. Kurulumun sonunda veya uygulamanın ana penceresinde **Chrome’a ekle** düğmesine bas. Chrome’un Uzantılar sayfası açılır.
2. Sağ üstte **Geliştirici modu**’nu aç. Küçük CANCKA penceresindeki yeşil **CANCKA’yı Chrome’a sürükle** kutusunu tutup Uzantılar sayfasının boş alanına bırak.
3. Chrome’daki yapboz simgesine basıp **CANCKA-Downloader**’ı raptiyeyle sabitle. YouTube’da **C** simgesine tıklamak indirmeyi başlatır. Biçimi değiştirmek için simgeye sağ tıkla.

Sürüklemek yerine klavyeyi kullanmak istersen küçük penceredeki **Klasör adresini kopyala** düğmesine bas. Chrome’da **Paketlenmemiş öğe yükle**’yi seç, klasör seçicisine adresi yapıştır ve onayla. Kurum tarafından yönetilen Chrome profillerinde eklenti yükleme izni gerekebilir.

Simgenin üzerindeki **↓** indirme sürüyor, **✓** dosya hazır, **!** hata anlamına gelir. Dosya adı veya hata ayrıntısı için simgenin üzerine gel. Windows uygulaması kapalıyken de indirme düğmesi çalışır.

## Tercihler ve güncelleme

- **Windows ile başlat** varsayılan olarak kapalıdır. **Sistem tepsisine küçült** açıktır. İkisini de **Ayarlar**’dan değiştirebilirsin. Tepsi seçeneği açıkken çarpı pencereyi gizler. Simgeye sol tıklayarak pencereyi açabilir, sağ tıklayıp **Çıkış** ile uygulamayı kapatabilirsin.
- Panoyu izleme isteğe bağlıdır ve başlangıçta kapalıdır. **Bağlantıyı kopyalayınca da indir** işaretliyken masaüstü uygulamasının açık olması yeterlidir.
- **Güncellemeyi denetle** yayımlanmış daha yeni bir sürüm varsa kurucu dosyasını GitHub’ın verdiği SHA-256 ile doğrular, kurar ve uygulamayı yeniden açar. **Güncellemeleri otomatik kontrol et** seçeneği açılışta ve altı saatte bir kontrol eder. Yeni sürüm varsa düğmede sürüm numarası görünür. Chrome dosyaları aynı kurulumla güncellenir. Gerekirse `chrome://extensions` içinden uzantıyı yeniden yükleyebilirsin.

## Geliştirme

Windows PowerShell’de `./build.ps1` çalıştır. Windows .NET Framework 4.x C# derleyicisi kullanılır. Uygulama ve kurucu `dist` altında üretilir.

İndirme motoru yt-dlp, YouTube JavaScript çalışma zamanı Deno, video birleştirici FFmpeg’dir. Ses modu `bestaudio`, video modu `bestvideo+bestaudio/best` kullanır. Tek indirme çağrısı yapılır. Parçalı aktarımlarda dört parçaya kadar eşzamanlı indirme kullanılabilir. Canlı yayın bitmeden dosya indirme ve oynatma listesini toplu indirme desteklenmez.

Yeni sürüm için `src/Product.cs`, `src/Updates.cs` ve `chrome/manifest.json` sürümlerini birlikte artır. Motor güncelleniyorsa `src/Setup.cs` ve `ffmpeg.json` içindeki dosya özetlerini de yenile. Derlediğin `CANCKA-Downloader-Kur.exe` dosyasını aynı depoda `vX.Y.Z` etiketli bir GitHub Release’e ekleyip yayımla. Chrome kimliği için manifestteki açık anahtarı koru.

Bağımlılıklar ve protokol hakkında [yt-dlp](https://github.com/yt-dlp/yt-dlp), [Deno](https://github.com/denoland/deno), [FFmpeg](https://ffmpeg.org/) ve [Chrome native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) belgelerine bakabilirsin.
