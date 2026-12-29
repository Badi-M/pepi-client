// PEPI Client: oyunları GitHub'dan indirir, açar, günceller, siler.
// Windows'un kendi C# derleyicisiyle derlenir (C# 5), o yüzden yeni sözdizimi kullanma. Derlemek için: derle.ps1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

#if ARENA
[assembly: AssemblyTitle("Arena Game")]
[assembly: AssemblyProduct("Arena Game")]
[assembly: AssemblyCopyright("© 2026 yagizdas ve Badi-M")]
#else
[assembly: AssemblyTitle("PEPI Client")]
[assembly: AssemblyProduct("PEPI Client")]
[assembly: AssemblyCopyright("© 2026 yagizdas ve Badi-M")]
#endif
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Pepi
{
    static class Program
    {
        public static string Veri;
        public static int GosterMesaji;
        // Aynı kod iki program olur: PEPI Client ve tek başına açılan Arena Game (ARENA ile derlenince).
#if ARENA
        const string Ad = "Arena Game", Kimlik = "PepiArena";
        static string adres;
        static bool hizli;
        static FileStream oyunKilidi;
#else
        const string Ad = "PEPI Client", Kimlik = "PepiClient";
#endif

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int p);

        [STAThread]
        static void Main(string[] args)
        {
            Veri = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PEPI Client");
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--veri") Veri = Path.GetFullPath(args[i + 1]);
#if ARENA
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--adres") adres = args[i + 1];
            hizli = args.Contains("--hizli");
#else
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--bekle") Guncelle.Bekle(args[i + 1]);
#endif

            string anahtar;
            using (var sha = SHA1.Create()) anahtar = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Veri.ToLowerInvariant()))).Replace("-", "");
            GosterMesaji = RegisterWindowMessage(Kimlik + "Goster" + anahtar);
            bool ilk;
            using (var kilit = new Mutex(true, Kimlik + anahtar, out ilk))
            {
                if (!ilk) { AllowSetForegroundWindow(-1); PostMessage((IntPtr)0xffff, GosterMesaji, IntPtr.Zero, IntPtr.Zero); return; }
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                ServicePointManager.DefaultConnectionLimit = 8;
                AppDomain.CurrentDomain.AssemblyResolve += Coz;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { Baslat(); }
                catch (Exception e) { MessageBox.Show(Ad + " açılamadı.\n\n" + e.Message, Ad, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Baslat()
        {
            Directory.CreateDirectory(Veri);
            string bin = Path.Combine(Veri, "bin");
            Directory.CreateDirectory(bin);
            string yukleyici = Path.Combine(bin, "WebView2Loader.dll");
            byte[] icerik = Kaynak("lib/WebView2Loader.dll");
            if (!File.Exists(yukleyici) || new FileInfo(yukleyici).Length != icerik.Length) File.WriteAllBytes(yukleyici, icerik);
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(bin);
#if ARENA
            Kutuphane.AyarOku();
            var o = Kutuphane.Bul("arena");
            // Client o sırada oyunu indiriyor ya da siliyorsa bitmesini kısa süre bekle.
            for (int i = 0; i < 40 && (oyunKilidi = Kutuphane.Kilitle(o)) == null; i++) Thread.Sleep(250);
            if (oyunKilidi == null) throw new PepiHatasi("PEPI Client şu an Arena Game dosyalarıyla uğraşıyor. Bitince tekrar aç.");
            bool uygun = adres != null && adres.StartsWith(o.Adres, StringComparison.OrdinalIgnoreCase);
            Application.Run(new OyunPenceresi(null, o, uygun ? adres : o.Adres, hizli));
#else
            Guncelle.Temizle();
            Application.Run(new AnaPencere());
#endif
        }

        static Assembly Coz(object o, ResolveEventArgs e)
        {
            byte[] b = Kaynak("lib/" + new AssemblyName(e.Name).Name + ".dll");
            return b == null ? null : Assembly.Load(b);
        }

        public static byte[] Kaynak(string ad)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ad))
            {
                if (s == null) return null;
                var m = new MemoryStream();
                s.CopyTo(m);
                return m.ToArray();
            }
        }
    }
}
