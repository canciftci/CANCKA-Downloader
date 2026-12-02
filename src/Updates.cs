using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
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
        static readonly Guid WinTrustActionGenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        readonly string tag, hash;
        public string Version { get { return tag.Substring(1); } }
        Updates(string release, string digest) { tag = release; hash = digest; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WinTrustFileInfo
        {
            public uint StructSize;
            public string FilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WinTrustData
        {
            public uint StructSize;
            public IntPtr PolicyCallbackData;
            public IntPtr SIPClientData;
            public uint UIChoice;
            public uint RevocationChecks;
            public uint UnionChoice;
            public IntPtr FileInfoPtr;
            public uint StateAction;
            public IntPtr StateData;
            public IntPtr URLReference;
            public uint ProvFlags;
            public uint UIContext;
        }
        [DllImport("wintrust.dll", ExactSpelling = true)]
        static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WinTrustData data);
        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CryptQueryObject(int objectType, [MarshalAs(UnmanagedType.LPWStr)] string objectName,
            int expectedContentTypeFlags, int expectedFormatTypeFlags, int flags,
            out int encodingType, out int contentType, out int formatType,
            ref IntPtr certStore, ref IntPtr msg, IntPtr context);
        [DllImport("crypt32.dll", SetLastError = true)]
        static extern bool CryptMsgGetParam(IntPtr msg, int paramType, int index, byte[] data, ref int dataLen);
        [DllImport("crypt32.dll", SetLastError = true)]
        static extern bool CertCloseStore(IntPtr store, int flags);
        [DllImport("crypt32.dll", SetLastError = true)]
        static extern bool CryptMsgClose(IntPtr msg);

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
        static bool HasTrustedSignature(string file, out X509Certificate2 signer)
        {
            signer = null;
            var fileInfo = new WinTrustFileInfo {
                StructSize = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
                FilePath = file,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            var filePtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustFileInfo)));
            try {
                Marshal.StructureToPtr(fileInfo, filePtr, false);
                var data = new WinTrustData {
                    StructSize = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                    UIChoice = 2, // WTD_UI_NONE
                    RevocationChecks = 0, // WTD_REVOKE_NONE
                    UnionChoice = 1, // WTD_CHOICE_FILE
                    FileInfoPtr = filePtr,
                    StateAction = 0,
                    ProvFlags = 0x10, // WTD_CACHE_ONLY_URL_RETRIEVAL kept off; use defaults + disable UI
                    UIContext = 0
                };
                // Require an embedded timestamp so clock rollback cannot revive an expired signature.
                data.ProvFlags = 0; // default policy includes timestamp checks when present
                Guid action = WinTrustActionGenericVerifyV2;
                int status = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                if (status != 0) return false;
                var cert = X509Certificate.CreateFromSignedFile(file);
                signer = new X509Certificate2(cert);
                return true;
            } catch (CryptographicException) { return false; }
            finally { Marshal.FreeHGlobal(filePtr); }
        }
        static bool HasTimestamp(string file)
        {
            IntPtr store = IntPtr.Zero, msg = IntPtr.Zero;
            int encodingType, contentType, formatType;
            // CERT_QUERY_OBJECT_FILE + PKCS7 / embedded signed content.
            if (!CryptQueryObject(1, file, 0x400 | 0x2 | 0x40000, 0x2, 0,
                out encodingType, out contentType, out formatType, ref store, ref msg, IntPtr.Zero) || msg == IntPtr.Zero)
                return false;
            try {
                int size = 0;
                // CMSG_SIGNER_INFO_PARAM — need at least one signer.
                if (!CryptMsgGetParam(msg, 6, 0, null, ref size) || size <= 0) return false;
                var buffer = new byte[size];
                if (!CryptMsgGetParam(msg, 6, 0, buffer, ref size)) return false;
                string text = Encoding.ASCII.GetString(buffer);
                // RFC 3161 timestamp (1.3.6.1.4.1.311.3.3.1) or legacy countersignature (1.2.840.113549.1.9.6).
                return text.IndexOf("1.3.6.1.4.1.311.3.3.1", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("1.2.840.113549.1.9.6", StringComparison.Ordinal) >= 0;
            } finally {
                if (store != IntPtr.Zero) CertCloseStore(store, 0);
                if (msg != IntPtr.Zero) CryptMsgClose(msg);
            }
        }
        static string SimpleName(X509Certificate2 cert)
        {
            if (cert == null) return null;
            try { return cert.GetNameInfo(X509NameType.SimpleName, false); }
            catch (CryptographicException) { return null; }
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

            X509Certificate2 packageSigner;
            if (!HasTrustedSignature(file, out packageSigner) || !HasTimestamp(file))
                throw new InvalidDataException(Language.T("Yayıncı imzası doğrulanamadı. Kurucuyu ürün sayfasından kontrol edebilirsin.", "Publisher verification failed. Check the installer on the product page."));

            string currentPath = Assembly.GetExecutingAssembly().Location;
            X509Certificate2 appSigner;
            bool appSigned = HasTrustedSignature(currentPath, out appSigner);
            if (appSigned && appSigner != null && packageSigner != null &&
                String.Equals(appSigner.Subject, packageSigner.Subject, StringComparison.Ordinal))
                return;
            // v1.2.7 shipped unsigned and may only accept the first SignPath Foundation signed build.
            if (VersionName == "1.2.7" && !appSigned &&
                String.Equals(SimpleName(packageSigner), "SignPath Foundation", StringComparison.Ordinal))
                return;
            throw new InvalidDataException(Language.T("Yayıncı imzası doğrulanamadı. Kurucuyu ürün sayfasından kontrol edebilirsin.", "Publisher verification failed. Check the installer on the product page."));
        }
        public static void Discard(string file)
        {
            try { File.Delete(file); Directory.Delete(Path.GetDirectoryName(file)); }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}
