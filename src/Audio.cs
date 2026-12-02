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
        const string TitlePrefix = "CANCKA_TITLE:";
        const string FilePrefix = "CANCKA_FILE:";

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JobExtendedLimitInformation info, int length);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct JobBasicLimitInformation
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct JobExtendedLimitInformation
        {
            public JobBasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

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
                case "youtube.com": case "www.youtube.com": case "music.youtube.com":
                case "m.youtube.com": case "www.youtube-nocookie.com": case "youtube-nocookie.com":
                    if (path == "/watch") {
                        var values = HttpUtility.ParseQueryString(url.Query).GetValues("v");
                        id = values != null && values.Length == 1 ? values[0] : null;
                    }
                    else
                    {
                        var match = Regex.Match(path, @"^/(?:shorts|live|embed)/([A-Za-z0-9_-]{11})$");
                        id = match.Success ? match.Groups[1].Value : null;
                    }
                    break;
                default: return null;
            }
            return id != null && Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z") ? id : null;
        }

        public static string Download(string url, bool video, Action<string> titleReady = null, CancellationToken cancel = default(CancellationToken))
        {
            var id = VideoId(url);
            if (id == null) throw new ArgumentException(Language.T("Bir YouTube video bağlantısı kullan.", "Use a YouTube video link."));
            using (var gate = new Mutex(false, @"Local\CANCKADownloader-" + id + (video ? "-video" : "-audio")))
            {
                try
                {
                    try { if (!gate.WaitOne(0)) throw new InvalidOperationException(Language.T("Bu video zaten indiriliyor.", "This video is already downloading.")); }
                    catch (AbandonedMutexException) { }
                    try { return Fetch(id, video, titleReady, cancel); }
                    finally { gate.ReleaseMutex(); }
                }
                catch (IOException e) { throw new IOException(Language.T("Dosya kaydedilemedi. ", "Could not save the file. ") + e.Message, e); }
            }
        }

        static string Fetch(string id, bool video, Action<string> titleReady, CancellationToken cancel)
        {
            var folder = Downloads();
            // Hex preserves case-sensitive video IDs in Windows file and registry names.
            var key = BitConverter.ToString(Encoding.ASCII.GetBytes(id)).Replace("-", "") + (video ? "-v" : "-a");
            // Stage on the Downloads volume so moving a completed file is atomic, even on a redirected folder.
            var stage = Directory.CreateDirectory(Path.Combine(folder, ".cancka-" + key)).FullName;
            try {
                string downloaded;
                try { downloaded = RunDownloader(id, video, stage, titleReady, cancel, false); }
                catch (InvalidOperationException e) {
                    if (cancel.IsCancellationRequested) throw;
                    if (!LooksLikeNetworkIssue(e.Message)) throw;
                    downloaded = RunDownloader(id, video, stage, titleReady, cancel, true);
                }
                cancel.ThrowIfCancellationRequested();
                return Publish(downloaded, folder, video);
            } finally {
                try { Directory.Delete(stage, true); } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }

        static bool LooksLikeNetworkIssue(string message)
        {
            if (String.IsNullOrEmpty(message)) return false;
            var text = message.ToLowerInvariant();
            return text.Contains("timed out") || text.Contains("timeout") || text.Contains("network") ||
                text.Contains("connection") || text.Contains("unable to download") || text.Contains("urlopen") ||
                text.Contains("name or service not known") || text.Contains("temporary failure") ||
                text.Contains("errno") || text.Contains("ipv6") || text.Contains("failed to establish");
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

        static IntPtr AttachJob(Process process)
        {
            var job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return IntPtr.Zero;
            var info = new JobExtendedLimitInformation();
            info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if (!SetInformationJobObject(job, 9, ref info, Marshal.SizeOf(typeof(JobExtendedLimitInformation))) ||
                !AssignProcessToJobObject(job, process.Handle)) {
                CloseHandle(job);
                return IntPtr.Zero;
            }
            return job;
        }

        static string RunDownloader(string id, bool video, string folder, Action<string> titleReady, CancellationToken cancel, bool forceIpv4)
        {
            cancel.ThrowIfCancellationRequested();
            var bin = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motor");
            var start = new ProcessStartInfo {
                FileName = Path.Combine(bin, InstallFiles.Engine, InstallFiles.EngineExe), WorkingDirectory = bin,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                Arguments = "--ignore-config --no-plugin-dirs --no-playlist --no-overwrites --fixup detect_or_warn " +
                    "--cache-dir \"" + Path.Combine(bin,"cache","motor") + "\" " +
                    "--no-simulate --no-progress --encoding utf-8 --windows-filenames -N 8 " +
                    "--socket-timeout 15 --retries 5 --fragment-retries 5 --retry-sleep fragment:1 " +
                    (forceIpv4 ? "-4 " : "") +
                    (video ? "-f \"bestvideo+bestaudio/best\" --merge-output-format mkv " : "-f bestaudio ") +
                    "--ffmpeg-location \"" + Path.Combine(bin, "ffmpeg", InstallFiles.FfmpegExe) + "\" " +
                    "--match-filter \"live_status!=is_live & live_status!=is_upcoming\" " +
                    "--js-runtimes \"deno:" + Path.Combine(bin, InstallFiles.DenoExe) + "\" " +
                    "-P \"" + folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + ".\" " +
                    "-o \"%(title).120B.%(ext)s\" " +
                    "--print \"before_dl:" + TitlePrefix + "%(title)s\" --print \"after_move:" + FilePrefix + "%(filepath)s\" " +
                    "-- https://www.youtube.com/watch?v=" + id
            };
            start.EnvironmentVariables["DENO_DIR"] = Path.Combine(bin,"cache","js");
            var errors = new Queue<string>();
            var errorGate = new object();
            using (var process = new Process { StartInfo = start })
            {
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                    if (String.IsNullOrWhiteSpace(e.Data)) return;
                    lock (errorGate) {
                        if (errors.Count == 4) errors.Dequeue();
                        errors.Enqueue(e.Data);
                    }
                };
                process.Start();
                var job = AttachJob(process);
                try {
                    using (cancel.Register(delegate {
                        try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) {} catch (System.ComponentModel.Win32Exception) {}
                    })) {
                        process.BeginErrorReadLine();
                        string line, title = null, output = null;
                        while ((line = process.StandardOutput.ReadLine()) != null) {
                            cancel.ThrowIfCancellationRequested();
                            if (line.StartsWith(TitlePrefix, StringComparison.Ordinal)) {
                                title = line.Substring(TitlePrefix.Length);
                                if (titleReady != null && !String.IsNullOrWhiteSpace(title)) titleReady(title);
                            } else if (line.StartsWith(FilePrefix, StringComparison.Ordinal))
                                output = line.Substring(FilePrefix.Length);
                        }
                        process.WaitForExit();
                        // Drain async stderr callbacks that may still be in flight.
                        try { process.WaitForExit(1000); } catch (SystemException) {}
                        if (cancel.IsCancellationRequested)
                            throw new OperationCanceledException(Language.T("İndirme iptal edildi.", "Download cancelled."));
                        string[] snapshot;
                        lock (errorGate) snapshot = errors.ToArray();
                        if (process.ExitCode != 0)
                            throw new InvalidOperationException(snapshot.Length == 0 ? Language.T("İndirme tamamlanamadı.", "Download failed.") : String.Join("\n", snapshot));
                        if (String.IsNullOrWhiteSpace(output) || !File.Exists(output) ||
                            !String.Equals(Path.GetDirectoryName(Path.GetFullPath(output)).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException(Language.T("Hazır ses dosyası bulunamadı. Yayın henüz bitmemiş olabilir.", "No downloaded file was found. The broadcast may still be live."));
                        return Path.GetFullPath(output);
                    }
                } finally {
                    if (job != IntPtr.Zero) CloseHandle(job);
                }
            }
        }
    }
}
