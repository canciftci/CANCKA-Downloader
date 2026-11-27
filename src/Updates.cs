using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

namespace CanckaDownloader
{
    internal sealed class Updates
    {
        public const string VersionName = "1.2.5";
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
            string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CANCKA-" + Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(dir, Installer);
            using (var client = Client())
                await client.DownloadFileTaskAsync("https://github.com/" + Repo + "/releases/download/" + tag + "/" + Installer, file);
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                if (!String.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Language.T("Güncelleme dosyasının SHA-256 değeri eşleşmedi.", "The update file failed SHA-256 verification."));
            return file;
        }
    }
}
