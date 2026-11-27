# CANCKA Downloader

Windows için YouTube ve YouTube Music indiricisi. Şarkıları YouTube’un sunduğu ses biçiminde kaydeder. Videoyu da istiyorsan **Video + ses** seçeneğini kullanabilirsin.

**[Windows için indir](https://github.com/canciftci/CANCKA-Downloader/releases/latest/download/CANCKA-Downloader-Kur.exe)** · [Sürüm notları](https://github.com/canciftci/CANCKA-Downloader/releases/latest)

## Kullanım

Windows 10 veya 11’in 64 bit sürümünde kurucuyu aç. İlk kurulumda gerekli bileşenler internetten indirilir.

- **Bağlantıdan indir.** YouTube bağlantısını uygulamaya yapıştır. Dosyalar Windows’un **İndirilenler** klasörüne kaydedilir. İnen şarkının satırına tıklayınca dosya klasöründe seçilir. Tamamlandı bildiriminden de **Klasörde göster** seçeneğini kullanabilirsin.
- **Chrome’dan indir.** CANCKA açıkken bir YouTube videosuna git. YouTube logosunun sağında **CANCKA İndir** düğmesine bas. Düğme sığmazsa üst satırdaki boşlukta veya Chrome’un başlık çubuğunda küçük CANCKA simgesini kullan. Tam ekran gibi iki çubukta da yer bulunmayan durumlarda sistem tepsisindeki CANCKA simgesine tıklayarak açık klibi indirebilirsin. Uygulama penceresini tepsi simgesinin sağ tık menüsünden açabilirsin.
- **Biçimi seç.** İlk kurulumda **Ses** seçilidir. **Video + ses** seçersen program bu tercihi sonraki indirmelerde de kullanır.

Ses yeniden kodlanmaz. Örneğin YouTube’un sunduğu Opus akışı WebM, AAC akışı M4A olarak kaydedilebilir. Video ve ses ayrı akışlar hâlinde geldiğinde MKV dosyasında birleştirilir.

## Ayarlar

Pano takibi başlangıçta kapalıdır. Bir YouTube bağlantısını kopyaladığında indirme başlasın istiyorsan **Bağlantıyı kopyalayınca da indir** seçeneğini aç.

**Ayarlar** menüsünden Windows ile başlatmayı, sistem tepsisine küçültmeyi ve Chrome’daki indirme düğmesini yönetebilirsin. Yeni sürümleri uygulama içinden **Güncellemeyi denetle** ile kurabilirsin.

## Derleme ve sürüm

Windows PowerShell’de `./build.ps1` çalıştır. Uygulama ve kurucu `dist` klasöründe oluşturulur. İndirme için [yt-dlp](https://github.com/yt-dlp/yt-dlp), YouTube desteği için [Deno](https://github.com/denoland/deno), video ve sesi birleştirmek için [FFmpeg](https://ffmpeg.org/) kullanılır.

Yeni bir kararlı sürüm yayımlarken `src/Product.cs` ve `src/Updates.cs` içindeki sürüm numaralarını birlikte artır. Kurucuyu `CANCKA-Downloader-Kur.exe` adıyla `vX.Y.Z` etiketli GitHub Release’e ekle ve **Set as the latest release** seçili olarak yayımla. Web sitesindeki indirme düğmesi ve uygulamanın güncelleyicisi bu sürümü kullanır.
