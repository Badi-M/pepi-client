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

[assembly: AssemblyTitle("PEPI Client")]
[assembly: AssemblyProduct("PEPI Client")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Pepi
{
    static class Program
    {
        public static string Veri;
        public static int GosterMesaji;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        [STAThread]
        static void Main(string[] args)
        {
            Veri = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PEPI Client");
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--veri") Veri = Path.GetFullPath(args[i + 1]);

            string anahtar;
            using (var sha = SHA1.Create()) anahtar = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Veri.ToLowerInvariant()))).Replace("-", "");
            GosterMesaji = RegisterWindowMessage("PepiClientGoster" + anahtar);
            bool ilk;
            using (var kilit = new Mutex(true, "PepiClient" + anahtar, out ilk))
            {
                if (!ilk) { PostMessage((IntPtr)0xffff, GosterMesaji, IntPtr.Zero, IntPtr.Zero); return; }
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                ServicePointManager.DefaultConnectionLimit = 8;
                AppDomain.CurrentDomain.AssemblyResolve += Coz;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { Baslat(); }
                catch (Exception e) { MessageBox.Show("PEPI Client açılamadı.\n\n" + e.Message, "PEPI Client", MessageBoxButtons.OK, MessageBoxIcon.Error); }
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
            Application.Run(new AnaPencere());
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
