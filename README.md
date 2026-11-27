# CANCKA Downloader

Windows için YouTube ve YouTube Music indiricisi. Şarkıları YouTube’un sunduğu ses biçiminde kaydeder. Videoyu da istiyorsan **Video + ses** seçeneğini kullanabilirsin.

**[Windows için indir](https://github.com/canciftci/CANCKA-Downloader/releases/latest/download/CANCKA-Downloader-Kur.exe)** · [Sürüm notları](https://github.com/canciftci/CANCKA-Downloader/releases/latest)

## Kullanım

Windows 10 veya 11’in 64 bit sürümünde kurucuyu aç. Türkçe veya İngilizceyi seçip kurulumu başlat. Dil tercihini daha sonra Ayarlar → Dil / Language menüsünden değiştirebilirsin. İlk kurulumda gerekli bileşenler internetten indirilir.

- **Bağlantıdan indir.** YouTube bağlantısını uygulamaya yapıştır. Dosyalar Windows’un **İndirilenler** klasörüne kaydedilir. İnen şarkının satırına tıklayınca dosya klasöründe seçilir. Tamamlandı bildiriminden de **Klasörde göster** seçeneğini kullanabilirsin.
- **Chrome’dan indir.** CANCKA açıkken bir YouTube videosuna git. YouTube logosunun sağında **CANCKA İndir** düğmesine bas. Düğme sığmazsa üst satırdaki boşlukta veya Chrome’un başlık çubuğunda küçük CANCKA simgesini kullan. Tam ekranda fareyi hareket ettirince sol altta küçük CANCKA simgesi görünür. Simgeye tıklayınca açık video indirme listesine eklenir.
- **Birden fazla şarkı indir.** Sekmelerden peş peşe indirme başlatabilirsin. Üç dosya birlikte iner, diğerleri tıklama sırasıyla başlar. Bildirim her dosyanın durumunu gösterir. İndirdiğin şarkıya yeniden basarsan İndirilenler’e numaralı bir kopya eklenir.
- **Biçimi seç.** İlk kurulumda **Ses** seçilidir. **Video + ses** seçersen program bu tercihi sonraki indirmelerde de kullanır.

Ses yeniden kodlanmaz. Örneğin YouTube’un sunduğu Opus akışı WebM, AAC akışı M4A olarak kaydedilebilir. Video ve ses ayrı akışlar hâlinde geldiğinde MKV dosyasında birleştirilir.

## Ayarlar

Pano takibi başlangıçta kapalıdır. Bir YouTube bağlantısını kopyaladığında indirme başlasın istiyorsan **Bağlantıyı kopyalayınca da indir** seçeneğini aç.

**Ayarlar** menüsünden Windows ile başlatmayı, sistem tepsisine küçültmeyi ve Chrome’daki indirme düğmesini yönetebilirsin. İmzalı 1.2.7 ve sonraki sürümlerde **İmzalı güncellemeleri otomatik yükle** açıkken uygulama açılışta ve çalışırken 15 dakikada bir yeni sürümü kontrol eder. İndirme sırası doluyken kurulumu erteler. Seçeneği kapattığında **Güncellemeyi denetle** ile istediğin zaman güncelleyebilirsin.

## Derleme ve sürüm

NSIS 3 yüklü ve makensis.exe PATH üzerinde olmalı. Başka bir konum için -MakeNsis ile derleyicinin yolunu verebilirsin. Windows PowerShell’de `./build.ps1` çalıştır. Uygulama ve kurucu `dist` klasöründe oluşturulur. İndirme için [yt-dlp](https://github.com/yt-dlp/yt-dlp), YouTube desteği için [Deno](https://github.com/denoland/deno), video ve sesi birleştirmek için [FFmpeg](https://ffmpeg.org/) kullanılır.

Kaldırmak için Windows Ayarları → Yüklü uygulamalar veya Denetim Masası → Programlar ve Özellikler üzerinden CANCKA’yı seç. İndirilen şarkılar ve videolar korunur.

İmzalı dağıtım için Windows SDK SignTool ve doğrulanmış yayıncı sertifikasıyla `./build.ps1 -Release -SignerThumbprint <parmak-izi>` çalıştır. Bu işlem ana uygulamayı, bakım aracını, kaldırıcıyı ve kurucuyu zaman damgasıyla imzalar.

Yeni bir kararlı sürüm için `src/Product.cs` içindeki sürümü artır. Değişiklikler GitHub’daki main dalına ulaştığında `./publish.ps1 -SignerThumbprint <parmak-izi>` imzalı derlemeyi yapar ve kararlı sürümü yayımlar. Windows kurucusu, sitedeki indirme bağlantısı ve uygulamanın güncelleyicisi aynı GitHub Release’i kullanır. 1.2.6 kullananlar ilk imzalı sürüme **Güncellemeyi denetle** düğmesiyle geçebilir.
