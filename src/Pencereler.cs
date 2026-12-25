// Ana pencere (arayüz ui/ klasöründen gelir) ve oyun penceresi.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Pepi
{
    static class Ortak
    {
        static Task<CoreWebView2Environment> ortam;
        public static Task<CoreWebView2Environment> Ortam()
        {
            // Oda kuran oyuncunun oyunu arka planda yavaşlamasın diye kısma ayarları kapalı.
            if (ortam == null) ortam = CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Veri, "tarayici"), new CoreWebView2EnvironmentOptions(
                "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --force_high_performance_gpu", "tr"));
            return ortam;
        }

        public static string Tur(string yol)
        {
            switch (Path.GetExtension(yol).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".js": case ".mjs": return "text/javascript; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".webp": return "image/webp";
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".svg": return "image/svg+xml";
                case ".woff2": return "font/woff2";
                case ".mp3": return "audio/mpeg";
                case ".ogg": return "audio/ogg";
                case ".wav": return "audio/wav";
                case ".wasm": return "application/wasm";
                case ".glb": return "model/gltf-binary";
                default: return "application/octet-stream";
            }
        }

        public static void Cevapla(CoreWebView2 w, CoreWebView2WebResourceRequestedEventArgs e, byte[] b, string yol, string ek)
        {
            e.Response = b == null
                ? w.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Yok", "Cache-Control: no-store")
                : w.Environment.CreateWebResourceResponse(new MemoryStream(b), 200, "OK", "Content-Type: " + Tur(yol) + "\r\nCache-Control: no-store" + ek);
        }

        public static void DisariAc(string url)
        {
            Uri u;
            if (Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https") Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        }

        public static Icon Simge() { try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; } }
    }

    class AnaPencere : Form
    {
        const string Adres = "https://istemci.pepi.invalid/";
        const string PatchAdresi = "https://raw.githubusercontent.com/yagizdas/arena_game/main/src/data/patch-notes.js";
        const string HaberAdresi = "https://badi-m.github.io/pepi-official/haberler.js";

        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(28, 16, 80) };
        readonly Dictionary<string, OyunPenceresi> acik = new Dictionary<string, OyunPenceresi>();
        readonly System.Windows.Forms.Timer saat = new System.Windows.Forms.Timer { Interval = 3000 };
        readonly Dictionary<string, object> notlar = new Dictionary<string, object>();
        DateTime sonHaber = DateTime.MinValue, sonBakis = DateTime.MinValue;
        bool hazir, bakiyor, cevrimdisi, normaldi = true;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, int f);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        public AnaPencere()
        {
            Text = "PEPI Client";
            Icon = Ortak.Simge();
            BackColor = Color.FromArgb(28, 16, 80);
            StartPosition = FormStartPosition.CenterScreen;
            float o; using (var g = CreateGraphics()) o = g.DpiX / 96f;
            var alan = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size((int)Math.Min(980 * o, alan.Width), (int)Math.Min(620 * o, alan.Height));
            Size = new Size((int)Math.Min(1320 * o, alan.Width * .94), (int)Math.Min(820 * o, alan.Height * .94));
            Controls.Add(web);
            Kutuphane.AyarOku();
            saat.Tick += delegate
            {
                var d = Kutuphane.Bul("drive");
                bool a = Kutuphane.DriveAcik();
                if (a != d.Acik) { d.Acik = a; if (!a) GeriGel(); Durum(true); }
                if ((DateTime.UtcNow - sonBakis).TotalMinutes > 15) Bak();
            };
        }

        // Windows'un başlık çubuğu yerine arayüzün kendi çubuğu var. Kenarlar, gölge ve ekrana yaslama aynen kalır.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)
            {
                int ust = Marshal.ReadInt32(m.LParam, 4);
                base.WndProc(ref m);
                if (IsZoomed(Handle)) ust += GetSystemMetrics(33) + GetSystemMetrics(92);
                Marshal.WriteInt32(m.LParam, 4, ust);
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x47)
            {
                // WinForms, olmayan başlık çubuğunun boyunu ekleyip pencereyi her geri gelişte uzatır. Windows'un verdiği boyut korunur.
                bool normal = !IsZoomed(Handle) && !IsIconic(Handle), dondu = normal && !normaldi;
                normaldi = normal;
                RECT r; GetWindowRect(Handle, out r);
                base.WndProc(ref m);
                if (dondu) SetWindowPos(Handle, IntPtr.Zero, r.L, r.T, r.R - r.L, r.B - r.T, 0x14);
                return;
            }
            if (m.Msg == Program.GosterMesaji && m.Msg != 0) GeriGel();
            base.WndProc(ref m);
        }

        void GeriGel()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int koyu = 1, renk = 0x50101c;
            DwmSetWindowAttribute(Handle, 20, ref koyu, 4);
            DwmSetWindowAttribute(Handle, 34, ref renk, 4);
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                await web.EnsureCoreWebView2Async(await Ortak.Ortam());
                var c = web.CoreWebView2;
                c.Settings.AreDefaultContextMenusEnabled = false;
                c.Settings.IsStatusBarEnabled = false;
                c.Settings.IsZoomControlEnabled = false;
                c.Settings.AreDevToolsEnabled = false;
                c.Settings.AreBrowserAcceleratorKeysEnabled = false;
                c.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                c.WebResourceRequested += (s, a) =>
                {
                    // Arayüz sadece kendi içindeki dosyaları yükler, başka hiçbir adrese gidemez.
                    string u = a.Request.Uri, yol = u.StartsWith(Adres) ? new Uri(u).AbsolutePath.TrimStart('/') : "?";
                    if (yol == "") yol = "index.html";
                    Ortak.Cevapla(c, a, Program.Kaynak("ui/" + yol), yol, yol == "kutu.html"
                        ? "\r\nContent-Security-Policy: sandbox allow-scripts; default-src 'none'; script-src 'unsafe-inline' 'unsafe-eval'"
                        : "\r\nContent-Security-Policy: default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'none'");
                };
                c.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith(Adres)) a.Cancel = true; };
                c.NewWindowRequested += (s, a) => { a.Handled = true; };
                c.WebMessageReceived += async (s, a) =>
                {
                    if (!a.Source.StartsWith(Adres)) return;
                    var j = Kutuphane.Json.Deserialize<Dictionary<string, object>>(a.WebMessageAsJson);
                    await Komut(j);
                };
                c.Navigate(Adres);
            }
            catch (Exception h)
            {
                MessageBox.Show(this, "Arayüz açılamadı. Microsoft Edge WebView2 kurulu olmalı.\n\n" + h.Message, "PEPI Client", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            var mesgul = Kutuphane.Oyunlar.FirstOrDefault(o => o.Is != "");
            if (e.CloseReason == CloseReason.UserClosing && (mesgul != null || acik.Count > 0))
            {
                string soru = mesgul != null ? mesgul.Ad + " için işlem sürüyor. Yine de kapatılsın mı?" : acik.Values.First().Text + " açık. Client kapanırsa oyun da kapanır. Kapatılsın mı?";
                if (MessageBox.Show(this, soru, "PEPI Client", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (hazir) Gonder(new { tur = "pencere", buyuk = WindowState == FormWindowState.Maximized }); }

        void Gonder(object o) { if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(Kutuphane.Json.Serialize(o)); }
        void Hata(string id, string m) { Gonder(new { tur = "hata", oyun = id, mesaj = m }); }

        void Durum(bool hemen)
        {
            if (!hemen && (DateTime.UtcNow - sonHaber).TotalMilliseconds < 120) return;
            sonHaber = DateTime.UtcNow;
            var d = new Dictionary<string, object>();
            foreach (var o in Kutuphane.Oyunlar)
            {
                // İndirme sürerken her adımda diske ve kayıt defterine bakmaya gerek yok.
                if (o.Is == "indiriyor" && !hemen) { d[o.Id] = new { kismi = true, @is = o.Is, indi = o.Indi, toplam = o.Toplam }; continue; }
                var k = Kutuphane.Kurulu(o);
                d[o.Id] = new
                {
                    kurulu = k != null, surum = k == null ? null : k.Surum, tarih = k == null ? null : k.Tarih, boyut = k == null ? 0 : k.Boyut,
                    yeniSurum = o.YeniSurum, yeniTarih = o.YeniTarih, guncelleme = Kutuphane.GuncellemeVar(o, k),
                    @is = o.Is, indi = o.Indi, toplam = o.Toplam, acik = o.Acik
                };
            }
            Gonder(new { tur = "durum", oyunlar = d, cevrimdisi, ayar = new { klasor = Kutuphane.OyunKlasoru, otomatik = Kutuphane.AyarAcik("otomatik"), kucult = Kutuphane.AyarAcik("kucult") } });
        }

        // GitHub'a bakar: yeni sürüm, yama notları, haberler.
        async void Bak()
        {
            if (bakiyor) return;
            bakiyor = true; sonBakis = DateTime.UtcNow;
            try
            {
                var isler = Kutuphane.Oyunlar.Select(o => Kutuphane.SurumeBak(o)).ToArray();
                var patch = Kutuphane.Metin(PatchAdresi);
                var haber = Kutuphane.Metin(HaberAdresi);
                var c = await Task.WhenAll(isler);
                for (int i = 0; i < c.Length; i++) notlar[Kutuphane.Oyunlar[i].Id] = c[i].Metin;
                notlar["patch"] = (await patch).Metin;
                notlar["haber"] = (await haber).Metin;
                cevrimdisi = c.All(x => !x.Canli);
                Gonder(new { tur = "notlar", notlar });
                Durum(true);
                if (!cevrimdisi && Kutuphane.AyarAcik("otomatik"))
                    foreach (var o in Kutuphane.Oyunlar)
                        if (!o.Program && !o.Acik && o.Is == "" && Kutuphane.GuncellemeVar(o, Kutuphane.Kurulu(o))) await Kur(o);
            }
            catch (Exception e) { Hata(null, e.Message); }
            finally { bakiyor = false; Gonder(new { tur = "bakti" }); }
        }

        async Task Kur(Oyun o)
        {
            if (o.Is != "") return;
            if (o.Acik) { Hata(o.Id, o.Ad + " açık. Önce oyunu kapat."); return; }
            string once = "";
            await Dene(o, () => Kutuphane.Kur(o, () => { bool d = o.Is != once || o.Indi == 0; once = o.Is; Durum(d); }));
        }

        async Task Dene(Oyun o, Func<Task> f)
        {
            try { await f(); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Hata(o == null ? null : o.Id, e.Message); }
            Durum(true);
        }

        public void Oyna(Oyun o, string adres)
        {
            if (o.Is != "") return;
            OyunPenceresi p;
            if (acik.TryGetValue(o.Id, out p)) { p.OneGel(); return; }
            if (Kutuphane.Kurulu(o) == null) { Durum(true); Hata(o.Id, o.Ad + " kurulu değil."); return; }
            if (o.Program)
            {
                string exe = Kutuphane.DriveExe();
                using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { }
            }
            else
            {
                p = new OyunPenceresi(this, o, adres ?? o.Adres);
                acik[o.Id] = p;
                p.FormClosed += delegate { acik.Remove(o.Id); o.Acik = false; GeriGel(); Durum(true); };
                p.Show();
            }
            o.Acik = true;
            Durum(true);
            if (Kutuphane.AyarAcik("kucult")) WindowState = FormWindowState.Minimized;
        }

        async Task Komut(Dictionary<string, object> j)
        {
            object x;
            string k = j.TryGetValue("k", out x) ? x as string : "", deger = j.TryGetValue("deger", out x) ? x as string : null;
            var o = j.TryGetValue("oyun", out x) ? Kutuphane.Bul(x as string) : null;
            try
            {
                switch (k)
                {
                    case "hazir": hazir = true; Kutuphane.Bul("drive").Acik = Kutuphane.DriveAcik(); Durum(true); saat.Start(); Bak(); break;
                    case "yenile": Bak(); break;
                    case "surukle": ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); break;
                    case "ustten": ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)12, IntPtr.Zero); break;
                    case "kucult": WindowState = FormWindowState.Minimized; break;
                    case "buyut": WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; break;
                    case "kapat": BeginInvoke((Action)Close); break;
                    case "kur": if (o != null) await Kur(o); break;
                    case "iptal": if (o != null && o.Is == "indiriyor" && o.Iptal != null) o.Iptal.Cancel(); break;
                    case "oyna": if (o != null) Oyna(o, null); break;
                    case "sil":
                        if (o == null || o.Is != "") break;
                        if (o.Acik) { Hata(o.Id, o.Ad + " açık. Önce oyunu kapat."); break; }
                        await Dene(o, () => Kutuphane.Sil(o, () => Durum(true)));
                        break;
                    case "klasorAc":
                        string yol = o == null ? Kutuphane.OyunKlasoru : o.Program ? Path.GetDirectoryName(Kutuphane.DriveExe() ?? "") : Kutuphane.Klasor(o);
                        if (o == null) Directory.CreateDirectory(yol);
                        if (Directory.Exists(yol)) Process.Start("explorer.exe", "\"" + yol + "\"");
                        break;
                    case "klasorSec":
                        if (Kutuphane.Oyunlar.Any(y => !y.Program && (y.Is != "" || y.Acik))) { Hata(null, "Klasörü değiştirmek için önce oyunları kapat ve indirmelerin bitmesini bekle."); break; }
                        using (var s = new FolderBrowserDialog { Description = "Oyunlar nereye kurulsun? Seçtiğin yere PEPI Oyunları klasörü açılır.", ShowNewFolderButton = true })
                            if (s.ShowDialog(this) == DialogResult.OK) await Dene(null, () => Kutuphane.Tasi(s.SelectedPath));
                        break;
                    case "ayar": if (deger == "otomatik" || deger == "kucult") { Kutuphane.AyarYaz(deger, !Kutuphane.AyarAcik(deger)); Durum(true); } break;
                    case "masaustu": Masaustu(); Gonder(new { tur = "tamam", mesaj = "Masaüstüne PEPI Client kısayolu kondu." }); break;
                    case "disari": Ortak.DisariAc(deger); break;
                }
            }
            catch (Exception e) { Hata(o == null ? null : o.Id, e.Message); }
        }

        // Programı kalıcı yerine kopyalar, kısayolu oraya verir. İndirildiği klasör silinse de çalışır.
        static void Masaustu()
        {
            string hedef = Path.Combine(Program.Veri, "PEPI Client.exe");
            if (!string.Equals(hedef, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, hedef, true);
            dynamic kabuk = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l = kabuk.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PEPI Client.lnk"));
            l.TargetPath = hedef;
            l.WorkingDirectory = Program.Veri;
            l.Description = "PEPI oyunları";
            l.Save();
        }

        // Bir oyunun içindeki link başka bir kurulu oyuna gidiyorsa client içinde açılır, yoksa tarayıcıda.
        public void LinkAc(string url)
        {
            var o = Kutuphane.Oyunlar.FirstOrDefault(x => !x.Program && url.StartsWith(x.Adres, StringComparison.OrdinalIgnoreCase));
            if (o != null && !o.Acik && Kutuphane.Kurulu(o) != null) Oyna(o, url); else Ortak.DisariAc(url);
        }
    }

    // İnen dosyalar oyunun gerçek adresinde gösterilir. Böylece oyunun verdiği oda linki arkadaşının tarayıcısında da açılır.
    class OyunPenceresi : Form
    {
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(28, 16, 80) };
        readonly AnaPencere ana;
        readonly Oyun oyun;
        readonly string adres;
        bool tam;

        public OyunPenceresi(AnaPencere a, Oyun o, string url)
        {
            ana = a; oyun = o; adres = url;
            Text = o.Ad;
            Icon = Ortak.Simge();
            BackColor = Color.FromArgb(28, 16, 80);
            StartPosition = FormStartPosition.CenterScreen;
            var alan = Screen.PrimaryScreen.WorkingArea;
            Size = new Size((int)(alan.Width * .85), (int)(alan.Height * .85));
            WindowState = FormWindowState.Maximized;
            Controls.Add(web);
            web.KeyDown += (s, e) => { if (e.KeyCode == Keys.F11) { e.Handled = true; TamEkran(!tam); } };
        }

        public void OneGel() { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Maximized; Activate(); }

        void TamEkran(bool v)
        {
            if (tam == v) return;
            tam = v;
            if (v) { WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; }
            else { FormBorderStyle = FormBorderStyle.Sizable; }
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                await web.EnsureCoreWebView2Async(await Ortak.Ortam());
                var c = web.CoreWebView2;
                c.Settings.IsStatusBarEnabled = false;
                c.Settings.AreBrowserAcceleratorKeysEnabled = false;
                c.Settings.AreDefaultContextMenusEnabled = false;
                c.Settings.IsZoomControlEnabled = false;
                c.AddWebResourceRequestedFilter(oyun.Adres + "*", CoreWebView2WebResourceContext.All);
                c.WebResourceRequested += (s, a) =>
                {
                    string d = Kutuphane.DosyaBul(oyun, a.Request.Uri);
                    Ortak.Cevapla(c, a, d == null ? null : File.ReadAllBytes(d), d ?? "", "");
                };
                c.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith(oyun.Adres, StringComparison.OrdinalIgnoreCase)) { a.Cancel = true; ana.LinkAc(a.Uri); } };
                c.NewWindowRequested += (s, a) => { a.Handled = true; ana.LinkAc(a.Uri); };
                c.PermissionRequested += (s, a) => { a.State = a.PermissionKind == CoreWebView2PermissionKind.ClipboardRead ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Default; };
                c.ContainsFullScreenElementChanged += (s, a) => TamEkran(c.ContainsFullScreenElement);
                c.WindowCloseRequested += (s, a) => Close();
                c.Navigate(adres);
                web.Focus();
            }
            catch (ObjectDisposedException) { }
            catch (Exception h) { MessageBox.Show(this, oyun.Ad + " açılamadı.\n\n" + h.Message, "PEPI Client", MessageBoxButtons.OK, MessageBoxIcon.Error); Close(); }
        }
    }
}
