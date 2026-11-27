using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

namespace CanckaDownloader
{
    internal sealed class Updates
    {
        public static readonly string VersionName = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        const string Repo = "canciftci/CANCKA-Downloader";
        const string Installer = "CANCKA-Downloader-Kur.exe";
        readonly string tag, hash;
        public string Version { get { return tag.Substring(1); } }
        Updates(string release, string digest) { tag = release; hash = digest; }
        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var client = new WebClient();
            client.Headers[HttpRequestHeader.UserAgent] = "CANCKA-Downloader/" + VersionName;
            return client;
        }
        public static async Task<Updates> Check()
        {
            using (var client = Client())
            {
                var data = await client.DownloadStringTaskAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
                var release = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(data);
                string tag = (string)release["tag_name"];
                if (!Regex.IsMatch(tag, @"\Av\d+\.\d+\.\d+\z")) throw new InvalidDataException(Language.T("Sürüm numarası okunamadı.", "Could not read the version number."));
                if (new Version(tag.Substring(1)) <= new Version(VersionName)) return null;
                foreach (Dictionary<string,object> asset in (IEnumerable)release["assets"])
                {
                    if ((string)asset["name"] != Installer) continue;
                    string digest = asset.ContainsKey("digest") ? asset["digest"] as string : null;
                    if (digest != null && Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
                        return new Updates(tag, digest.Substring(7));
                }
                throw new InvalidDataException(Language.T("Doğrulanabilir kurulum dosyası bulunamadı.", "No verifiable installer was found."));
            }
        }
        public async Task<string> GetInstaller()
        {
            string dir = Directory.CreateDirectory(Path.Combine(InstallFiles.Root, "updates", Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(dir, Installer);
            try {
                using (var client = Client())
                    await client.DownloadFileTaskAsync("https://github.com/" + Repo + "/releases/download/" + tag + "/" + Installer, file);
                return file;
            } catch { Discard(file); throw; }
        }
        public void Verify(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                if (!String.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Language.T("Güncelleme dosyasının SHA-256 değeri eşleşmedi.", "The update file failed SHA-256 verification."));
            var info = FileVersionInfo.GetVersionInfo(file);
            if (info.ProductName != "CANCKA-Downloader" || info.FileVersion != Version + ".0")
                throw new InvalidDataException(Language.T("Kurucunun ürün veya sürüm bilgisi eşleşmedi.", "The installer product or version does not match."));

            string shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            const string script = "$ErrorActionPreference='Stop'; " +
                "$new=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $env:CANCKA_PACKAGE; " +
                "$app=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $env:CANCKA_CURRENT; " +
                "if ($new.Status -ne 'Valid' -or !$new.TimeStamperCertificate) {exit 1}; " +
                "if ($app.Status -eq 'Valid' -and $app.SignerCertificate.Subject -ceq $new.SignerCertificate.Subject) {exit 0}; " +
                "if ($env:CANCKA_CURRENT_VERSION -eq '1.2.7' -and $app.Status -eq 'NotSigned' -and " +
                "$new.SignerCertificate.GetNameInfo('SimpleName',$false) -ceq 'SignPath Foundation') {exit 0}; exit 1";
            var options = new ProcessStartInfo(shell, "-NoLogo -NoProfile -NonInteractive -Command \"" + script + "\"") {
                UseShellExecute = false, CreateNoWindow = true
            };
            options.EnvironmentVariables["PSModulePath"] = Path.Combine(Path.GetDirectoryName(shell), "Modules");
            options.EnvironmentVariables["CANCKA_PACKAGE"] = file;
            options.EnvironmentVariables["CANCKA_CURRENT"] = Assembly.GetExecutingAssembly().Location;
            options.EnvironmentVariables["CANCKA_CURRENT_VERSION"] = VersionName;
            using (var verifier = Process.Start(options)) {
                if (!verifier.WaitForExit(60000)) {
                    verifier.Kill();
                    throw new TimeoutException(Language.T("Yayıncı imzası zamanında doğrulanamadı.", "Publisher verification timed out."));
                }
                if (verifier.ExitCode != 0)
                    throw new InvalidDataException(Language.T("Yayıncı imzası doğrulanamadı. Kurucuyu ürün sayfasından kontrol edebilirsin.", "Publisher verification failed. Check the installer on the product page."));
            }
        }
        public static void Discard(string file)
        {
            try { File.Delete(file); Directory.Delete(Path.GetDirectoryName(file)); }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}
