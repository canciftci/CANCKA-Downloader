using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;

namespace CanckaDownloader
{
    internal static class Audio
    {
        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        public static string Downloads()
        {
            var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr value;
            Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out value));
            try { return Directory.CreateDirectory(Marshal.PtrToStringUni(value)).FullName; }
            finally { Marshal.FreeCoTaskMem(value); }
        }

        public static string VideoId(string input)
        {
            Uri url;
            if (String.IsNullOrWhiteSpace(input) || !Uri.TryCreate(input.Trim(), UriKind.Absolute, out url)
                || (url.Scheme != "https" && url.Scheme != "http") || !url.IsDefaultPort
                || url.UserInfo.Length != 0) return null;
            var path = url.AbsolutePath.TrimEnd('/');
            string id;
            switch (url.IdnHost.ToLowerInvariant())
            {
                case "youtu.be": id = path.TrimStart('/'); break;
                case "youtube.com": case "www.youtube.com": case "music.youtube.com": case "m.youtube.com":
                    if (path == "/watch") id = HttpUtility.ParseQueryString(url.Query)["v"];
                    else
                    {
                        var match = Regex.Match(path, @"^/(?:shorts|live|embed)/([A-Za-z0-9_-]{11})$");
                        id = match.Groups[1].Value;
                    }
                    break;
                default: return null;
            }
            return id != null && Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z") ? id : null;
        }

        public static string Download(string url, bool video)
        {
            var id = VideoId(url);
            if (id == null) throw new ArgumentException("Bir YouTube video bağlantısı kullan.");
            using (var gate = new Mutex(false, @"Local\CANCKADownloader-" + id + (video ? "-video" : "-audio")))
            {
                try
                {
                    try { if (!gate.WaitOne(0)) throw new InvalidOperationException("Bu video zaten indiriliyor."); }
                    catch (AbandonedMutexException) { }
                    try { return Fetch(id, video); }
                    finally { gate.ReleaseMutex(); }
                }
                catch (IOException e) { throw new IOException("Dosya kaydedilemedi. " + e.Message, e); }
            }
        }

        static string Fetch(string id, bool video)
        {
            var folder = Downloads();
            // Hex preserves case-sensitive video IDs in Windows file and registry names.
            var key = BitConverter.ToString(Encoding.ASCII.GetBytes(id)).Replace("-", "") + (video ? "-v" : "-a");
            const string cache = @"HKEY_CURRENT_USER\Software\CANCKA\Downloader\Files";
            var previous = Microsoft.Win32.Registry.GetValue(cache, key, null) as string[];
            if (previous != null && previous.Length == 3 && previous[0] == Path.GetFileName(previous[0])) {
                var file = new FileInfo(Path.Combine(folder, previous[0]));
                if (file.Exists && file.Length.ToString() == previous[1] && file.LastWriteTimeUtc.Ticks.ToString() == previous[2])
                    return file.FullName;
            }

            // Stage on the Downloads volume so moving a completed file is atomic, even on a redirected folder.
            var stage = Directory.CreateDirectory(Path.Combine(folder, ".cancka-" + key)).FullName;
            try {
                var downloaded = RunDownloader(id, video, stage);
                var file = new FileInfo(Publish(downloaded, folder, video));
                Microsoft.Win32.Registry.SetValue(cache, key, new[] {
                    file.Name, file.Length.ToString(), file.LastWriteTimeUtc.Ticks.ToString()
                }, Microsoft.Win32.RegistryValueKind.MultiString);
                return file.FullName;
            } finally {
                // A failed transfer may leave a resumable part file.
                try { Directory.Delete(stage); } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }

        static string Publish(string downloaded, string folder, bool video)
        {
            var title = Path.GetFileNameWithoutExtension(downloaded);
            var extension = Path.GetExtension(downloaded);
            for (int number = 1; ; number++) {
                string suffix = (video ? " - Video" : "") + (number == 1 ? "" : " (" + number + ")") + " [canciftci.com]";
                var dest = Path.Combine(folder, title + suffix + extension);
                try { File.Move(downloaded, dest); return dest; }
                catch (IOException) { if (!File.Exists(dest) && !Directory.Exists(dest)) throw; }
            }
        }

        static string RunDownloader(string id, bool video, string folder)
        {
            var bin = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motor");
            var start = new ProcessStartInfo {
                FileName = Path.Combine(bin, "yt-dlp.exe"), WorkingDirectory = bin,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                Arguments = "--ignore-config --no-plugin-dirs --no-playlist --no-overwrites --fixup never " +
                    "--no-simulate --no-progress --encoding utf-8 --windows-filenames -N 4 " +
                    (video ? "-f \"bestvideo+bestaudio/best\" --merge-output-format mkv " : "-f bestaudio ") +
                    "--ffmpeg-location \"" + Path.Combine(bin, "ffmpeg") + "\" " +
                    "--match-filter \"live_status!=is_live & live_status!=is_upcoming\" " +
                    "--js-runtimes \"deno:" + Path.Combine(bin, "deno.exe") + "\" " +
                    "-P \"" + folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + ".\" " +
                    "-o \"%(title).120B.%(ext)s\" --print after_move:filepath " +
                    "-- https://www.youtube.com/watch?v=" + id
            };
            var errors = new Queue<string>();
            using (var process = new Process { StartInfo = start })
            {
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                    if (String.IsNullOrWhiteSpace(e.Data)) return;
                    if (errors.Count == 4) errors.Dequeue();
                    errors.Enqueue(e.Data);
                };
                process.Start();
                process.BeginErrorReadLine();
                var output = process.StandardOutput.ReadToEnd().TrimEnd('\r', '\n');
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException(errors.Count == 0 ? "İndirme tamamlanamadı." : String.Join("\n", errors.ToArray()));
                if (String.IsNullOrEmpty(output) || !File.Exists(output) ||
                    !String.Equals(Path.GetDirectoryName(Path.GetFullPath(output)).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Hazır ses dosyası bulunamadı. Yayın henüz bitmemiş olabilir.");
                return Path.GetFullPath(output);
            }
        }
    }
}
