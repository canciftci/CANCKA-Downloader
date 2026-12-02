# CANCKA Downloader

Copyright © Can Çiftçi. CANCKA Downloader, [GNU GPL sürüm 3](LICENSE) (SPDX: `GPL-3.0-only`) ile dağıtılır. CANCKA adı ve logosu için bir marka lisansı verilmez. Üçüncü taraf bileşenleri kendi lisanslarına tabidir. [Code signing policy](SIGNING.md)

Windows için YouTube ve YouTube Music indiricisi. Şarkıları YouTube’un sunduğu ses biçiminde kaydeder. Videoyu da istiyorsan **Video + ses** seçeneğini kullanabilirsin.

**[Windows için indir](https://github.com/canciftci/CANCKA-Downloader/releases/latest/download/CANCKA-Downloader-Kur.exe)** · [Sürüm notları](https://github.com/canciftci/CANCKA-Downloader/releases/latest)

## Kullanım

Windows 10 veya 11’in 64 bit sürümünde kurucuyu aç. Türkçe veya İngilizceyi seçip kurulumu başlat. Dil tercihini daha sonra Ayarlar → Dil / Language menüsünden değiştirebilirsin. İlk kurulumda gerekli bileşenler internetten indirilir.

- **Bağlantıdan indir.** YouTube bağlantısını uygulamaya yapıştır. Dosyalar Windows’un **İndirilenler** klasörüne kaydedilir. İnen şarkının satırına tıklayınca dosya klasöründe seçilir. Tamamlandı bildiriminden de **Klasörde göster** seçeneğini kullanabilirsin.
- **Chrome’dan indir.** CANCKA açıkken bir YouTube videosuna git. YouTube logosunun sağında **CANCKA İndir** düğmesine bas. Düğme sığmazsa üst satırdaki boşlukta veya Chrome’un başlık çubuğunda küçük CANCKA simgesini kullan. Tam ekranda fareyi hareket ettirince sol altta küçük CANCKA simgesi görünür. Simgeye tıklayınca açık video indirme listesine eklenir.
- **Birden fazla şarkı indir.** Sekmelerden peş peşe indirme başlatabilirsin. Üç dosya birlikte iner, diğerleri tıklama sırasıyla başlar. Bildirim her dosyanın durumunu gösterir. İndirme sürerken bildirimdeki **İptal** ile tek bir indirmeyi durdurabilirsin. İndirdiğin şarkıya yeniden basarsan İndirilenler’e numaralı bir kopya eklenir.
- **Biçimi seç.** İlk kurulumda **Ses** seçilidir. **Video + ses** seçersen program bu tercihi sonraki indirmelerde de kullanır.
- **Chrome, Edge, Brave ve Opera.** Chromium tabanlı bu tarayıcılarda açık YouTube sekmesinin yanında indirme düğmesi görünür.

Ses yeniden kodlanmaz. Örneğin YouTube’un sunduğu Opus akışı WebM, AAC akışı M4A olarak kaydedilebilir. Video ve ses ayrı akışlar hâlinde geldiğinde MKV dosyasında birleştirilir.

## Ayarlar

Pano takibi başlangıçta kapalıdır. Bir YouTube bağlantısını kopyaladığında indirme başlasın istiyorsan **Bağlantıyı kopyalayınca da indir** seçeneğini aç.

**Ayarlar** menüsünden Windows ile başlatmayı, sistem tepsisine küçültmeyi ve YouTube indirme düğmesini yönetebilirsin. **Güncellemeleri otomatik denetle** açıkken uygulama açılışta ve çalışırken 15 dakikada bir yeni sürümü kontrol eder. Yeni sürümde CANCKA onay penceresi sorar; **Evet / Güncelle** dersen kurucu indirilir, doğrulanır ve indirmeler bitince uygulama kendini güncelleyip yeniden açılır. **Hayır / Daha sonra** dersen aynı sürüm 15 dakika sorulmaz; **Güncelle · X.Y.Z** düğmesinden istediğin zaman devam edebilirsin.

## Derleme ve sürüm

NSIS 3 yüklü ve makensis.exe PATH üzerinde olmalı. Başka bir konum için -MakeNsis ile derleyicinin yolunu verebilirsin. Windows PowerShell’de `./build.ps1` çalıştır. Uygulama ve kurucu `dist` klasöründe oluşturulur. İndirme için [yt-dlp](https://github.com/yt-dlp/yt-dlp), YouTube desteği için [Deno](https://github.com/denoland/deno), video ve sesi birleştirmek için [FFmpeg](https://ffmpeg.org/) kullanılır.

Kaldırmak için Windows Ayarları → Yüklü uygulamalar veya Denetim Masası → Programlar ve Özellikler üzerinden CANCKA’yı seç. İndirilen şarkılar ve videolar korunur.

SignPath proje kabulünden sonra yeni bir kararlı sürüm için `src/Product.cs` içindeki sürümü artırıp main dalına gönder. Windows release iş akışı derlemeyi yapar, bileşenleri imzaya sırayla gönderir ve imzalı kurucuyu GitHub Releases’te yayımlar. Yayıncının onayladığı bileşenleri her aşamada doğrular. Site ve güncelleyici aynı kararlı sürümü kullanır. 1.2.6 kullananlar **Güncellemeyi denetle** düğmesiyle 1.2.7’ye geçebilir. 1.2.7 kurucusu imzasızdır. İlk imzalı güncelleme daha yüksek bir sürüm numarasıyla dağıtılacaktır.
