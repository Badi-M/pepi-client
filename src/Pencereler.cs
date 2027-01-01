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
        const string HaberAdresi = "https://badi-m.github.io/pepi-site/haberler.js";

        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(28, 16, 80) };
        readonly Dictionary<string, OyunPenceresi> acik = new Dictionary<string, OyunPenceresi>();
        readonly System.Windows.Forms.Timer saat = new System.Windows.Forms.Timer { Interval = 3000 };
        readonly Dictionary<string, object> notlar = new Dictionary<string, object>();
        DateTime sonHaber = DateTime.MinValue, sonBakis = DateTime.MinValue;
        bool hazir, bakiyor, cevrimdisi, normaldi = true;
        readonly Arkadaslik arkadaslar = new Arkadaslik(Program.Veri);
        string sohbet;                       // arayüzde açık olan sohbet
        string sonOyun;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, int f);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool b);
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
            YerlesigiYenile();
            arkadaslar.Degisti = ArkadaslariGonder;
            arkadaslar.MesajGeldi = (d, y) => Uyar(new { tur = "mesaj", kod = d.Kod, ad = d.Ad, yazi = y });
            arkadaslar.IstekGeldi = (d, ad) => Uyar(new { tur = "istek", ad });
            arkadaslar.DavetGeldi = d => Uyar(new { tur = "davetGeldi" });
            arkadaslar.DavetCevabi = (d, g) => Gonder(new { tur = "tamam", mesaj = g ? d.Ad + " geliyor." : d.Ad + " şimdi gelemiyor." });
            saat.Tick += delegate
            {
                var d = Kutuphane.Bul("drive");
                bool a = Kutuphane.DriveAcik();
                if (a != d.Acik) { d.Acik = a; if (!a) GeriGel(); Durum(true); }
                foreach (var y in Kutuphane.Oyunlar)
                {
                    if (y.Exe == null || y.Is != "") continue;
                    a = Kutuphane.ExeAcik(y);
                    if (a != y.Acik) { y.Acik = a; if (!a) GeriGel(); Durum(true); }
                }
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

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            arkadaslar.Kapat();
            base.OnFormClosed(e);
        }

        void ArkadaslariGonder()
        {
            Gonder(arkadaslar.Liste());
            if (sohbet != null) Gonder(arkadaslar.Sohbet(sohbet));
        }

        // Client arkadaysa görev çubuğundaki simgesi yanıp söner.
        void Uyar(object o)
        {
            if (Form.ActiveForm != this) FlashWindow(Handle, true);
            Gonder(o);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (hazir) Gonder(new { tur = "pencere", buyuk = WindowState == FormWindowState.Maximized }); }

        void Gonder(object o) { if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(Kutuphane.Json.Serialize(o)); }
        void Hata(string id, string m) { Gonder(new { tur = "hata", oyun = id, mesaj = m }); }

        void Durum(bool hemen)
        {
            if (!hemen && (DateTime.UtcNow - sonHaber).TotalMilliseconds < 120) return;
            sonHaber = DateTime.UtcNow;
            // PEPI.GG bir rehber: yanında asıl oyun da açıksa o görünür.
            var oynanan = Kutuphane.Oyunlar.Where(o => o.Acik).OrderBy(o => o.Id == "gg").FirstOrDefault();
            string id = oynanan == null ? null : oynanan.Id;
            if (id != sonOyun) { sonOyun = id; arkadaslar.OyunDegisti(id); Gonder(arkadaslar.Liste()); }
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
            Gonder(new { tur = "durum", oyunlar = d, cevrimdisi, istemci = new { surum = Guncelle.Yazi, hazir = Guncelle.Hazir, elle = Guncelle.Elle }, ayar = new { klasor = Kutuphane.OyunKlasoru, otomatik = Kutuphane.AyarAcik("otomatik"), kucult = Kutuphane.AyarAcik("kucult") } });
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
                if (!cevrimdisi) KendiniGuncelle();
                if (!cevrimdisi && Kutuphane.AyarAcik("otomatik"))
                    foreach (var o in Kutuphane.Oyunlar)
                        if (!o.Program && !o.Acik && o.Is == "" && Kutuphane.GuncellemeVar(o, Kutuphane.Kurulu(o))) await Kur(o);
            }
            catch (Exception e) { Hata(null, e.Message); }
            finally { bakiyor = false; Gonder(new { tur = "bakti" }); }
        }

        async void KendiniGuncelle()
        {
            try { if (await Guncelle.Bak()) Durum(true); }
            catch (Exception e) { Hata(null, "Client güncellenemedi. " + e.Message); }
        }

        async Task Kur(Oyun o)
        {
            if (o.Is != "") return;
            if (o.Acik) { Hata(o.Id, o.Ad + " açık. Önce oyunu kapat."); return; }
            string once = "";
            await Kilitli(o, () => Kutuphane.Kur(o, () => { bool d = o.Is != once || o.Indi == 0; once = o.Is; Durum(d); }));
        }

        // Kendi exe'si olan oyun client dışında da açılmış olabilir.
        async Task Kilitli(Oyun o, Func<Task> f)
        {
            if (o.Exe == null) { await Dene(o, f); return; }
            using (var k = Kutuphane.Kilitle(o))
            {
                if (k == null) { o.Acik = true; Durum(true); Hata(o.Id, o.Ad + " açık. Önce oyunu kapat."); return; }
                await Dene(o, f);
            }
        }

        async Task Dene(Oyun o, Func<Task> f)
        {
            try { await f(); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Hata(o == null ? null : o.Id, e.Message); }
            Durum(true);
        }

        public void Oyna(Oyun o, string adres) { Oyna(o, adres, false); }
        void Oyna(Oyun o, string adres, bool davetle)
        {
            if (o.Is != "") return;
            OyunPenceresi p;
            if (acik.TryGetValue(o.Id, out p)) { if (davetle) p.DaveteGit(adres); p.OneGel(); return; }
            if (Kutuphane.Kurulu(o) == null) { Durum(true); Hata(o.Id, o.Ad + " kurulu değil."); return; }
            if (o.Program)
            {
                string exe = Kutuphane.DriveExe();
                using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { }
            }
            else if (o.Exe != null)
            {
                // Zaten açıksa ikinci exe, açık olan pencereyi öne getirip kapanır.
                bool acikti = Kutuphane.ExeAcik(o);
                if (!acikti) Kutuphane.ExeKoy(o);
                string ek = "--veri \"" + Program.Veri + "\" --hizli" + (adres != null && adres.IndexOf('"') < 0 ? " --adres \"" + adres + "\"" : "");
                var s = Process.Start(new ProcessStartInfo(Kutuphane.ExeYolu(o), ek) { UseShellExecute = false, WorkingDirectory = Kutuphane.OyunKlasoru });
                if (acikti) s.Dispose(); else o.Surec = s;
            }
            else
            {
                p = new OyunPenceresi(this, o, adres ?? o.Adres, true);
                if (davetle) p.DaveteGit(adres);
                acik[o.Id] = p;
                p.FormClosed += delegate { acik.Remove(o.Id); o.Acik = false; GeriGel(); Durum(true); };
                p.Show();
            }
            o.Acik = true;
            Durum(true);
            if (Kutuphane.AyarAcik("kucult")) WindowState = FormWindowState.Minimized;
        }

        // Oyun odada değilse önce oda kurdurur, sonra odanın kodunu arkadaşa yollar.
        async Task DavetEt(string kod, bool zorla)
        {
            try
            {
                arkadaslar.DavetOlurMu(kod);
                string id = Arkadaslik.DavetOyunlari.FirstOrDefault(x => x == sonOyun && acik.ContainsKey(x));
                if (id == null) throw new PepiHatasi("Davet için PMW ya da P1 2026 açık olmalı.");
                string oda = await acik[id].OdaKodu(zorla);
                if (oda == null) { Gonder(new { tur = "davetSor", kod }); return; }
                arkadaslar.DavetEt(kod, id, oda);
            }
            finally { Gonder(new { tur = "davetBitti", kod }); ArkadaslariGonder(); }
        }

        // Oyun yoksa indirir, eskiyse günceller, sonra doğrudan odaya sokar.
        async Task Katil(string kod)
        {
            var v = arkadaslar.DavetAl(kod);
            ArkadaslariGonder();
            var o = Kutuphane.Bul(v.Oyun);
            bool girdi = false;
            try
            {
                if (o.Is != "") throw new PepiHatasi(o.Ad + " için işlem sürüyor. Bitince yeniden katıl.");
                if (!o.Acik)
                {
                    bool kurulu = Kutuphane.Kurulu(o) != null;
                    if (kurulu && !bakiyor && Kutuphane.AyarAcik("otomatik")) await Task.WhenAny(Kutuphane.SurumeBak(o), Task.Delay(4000));
                    if (!kurulu || Kutuphane.AyarAcik("otomatik") && Kutuphane.GuncellemeVar(o, Kutuphane.Kurulu(o)))
                    {
                        Gonder(new { tur = "git", sayfa = o.Id });
                        await Kur(o);
                        if (IsDisposed || Kutuphane.Kurulu(o) == null) return;
                    }
                }
                // Sayı her seferinde değişir, oyun zaten açıksa da sayfa baştan yüklenip odaya girer.
                string tek = DateTime.UtcNow.Ticks.ToString();
                Oyna(o, o.Adres + (o.Id == "pmw" ? "?oda=" + v.Oda + "&davet=" + tek : "?davet=" + tek + "#oda=" + v.Oda), true);
                girdi = true;
                arkadaslar.DavetCevapla(kod, true);
            }
            finally { if (!girdi) arkadaslar.DavetGeriKoy(kod, v); ArkadaslariGonder(); }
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
                    case "hazir": hazir = true; Kutuphane.Bul("drive").Acik = Kutuphane.DriveAcik();
                        foreach (var y in Kutuphane.Oyunlar) if (y.Exe != null) y.Acik = Kutuphane.ExeAcik(y);
                        Durum(true); arkadaslar.Basla(); ArkadaslariGonder(); saat.Start(); Bak(); break;
                    case "yenile": Bak(); break;
                    case "yenidenAc":
                        if (Guncelle.Hazir == null) break;
                        if (acik.Count > 0 || Kutuphane.Oyunlar.Any(y => y.Is != "")) { Hata(null, "Önce oyunu kapat ve indirmelerin bitmesini bekle."); break; }
                        Guncelle.YenidenAc(); BeginInvoke((Action)Close); break;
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
                        await Kilitli(o, () => Kutuphane.Sil(o, () => Durum(true)));
                        if (o.Exe != null && Kutuphane.Kurulu(o) == null && KisayolHedefi(o.Exe) == Kutuphane.ExeYolu(o)) File.Delete(KisayolYolu(o.Exe));
                        break;
                    case "klasorAc":
                        if (o != null && o.Exe != null && Kutuphane.Kurulu(o) != null)
                        {
                            if (!o.Acik) Kutuphane.ExeKoy(o);
                            Process.Start("explorer.exe", "/select,\"" + Kutuphane.ExeYolu(o) + "\"");
                            break;
                        }
                        string yol = o == null ? Kutuphane.OyunKlasoru : o.Program ? Path.GetDirectoryName(Kutuphane.DriveExe() ?? "") : Kutuphane.Klasor(o);
                        if (o == null) Directory.CreateDirectory(yol);
                        if (Directory.Exists(yol)) Process.Start("explorer.exe", "\"" + yol + "\"");
                        break;
                    case "klasorSec":
                        if (Kutuphane.Oyunlar.Any(y => !y.Program && (y.Is != "" || y.Acik))) { Hata(null, "Klasörü değiştirmek için önce oyunları kapat ve indirmelerin bitmesini bekle."); break; }
                        using (var s = new FolderBrowserDialog { Description = "Oyunlar nereye kurulsun? Seçtiğin yere PEPI Oyunları klasörü açılır.", ShowNewFolderButton = true })
                            if (s.ShowDialog(this) == DialogResult.OK) await Dene(null, async () =>
                                {
                                    var tasinan = Kutuphane.Oyunlar.Where(z => z.Exe != null && KisayolHedefi(z.Exe) == Kutuphane.ExeYolu(z)).ToArray();
                                    await Kutuphane.Tasi(s.SelectedPath);
                                    foreach (var t in tasinan) Kisayol(t.Exe, Kutuphane.ExeYolu(t));
                                });
                        break;
                    case "ayar": if (deger == "otomatik" || deger == "kucult") { Kutuphane.AyarYaz(deger, !Kutuphane.AyarAcik(deger)); Durum(true); } break;
                    case "masaustu": Masaustu(); Gonder(new { tur = "tamam", mesaj = "Masaüstüne PEPI Client kısayolu kondu." }); break;
                    case "kisayol":
                        if (o == null || o.Exe == null || Kutuphane.Kurulu(o) == null) break;
                        if (!o.Acik) Kutuphane.ExeKoy(o);
                        Kisayol(o.Exe, Kutuphane.ExeYolu(o));
                        Gonder(new { tur = "tamam", mesaj = "Masaüstüne " + o.Ad + " kısayolu kondu." });
                        break;
                    case "disari": Ortak.DisariAc(deger); break;
                    case "profil": arkadaslar.ProfilYaz(deger, j.TryGetValue("renk", out x) && x is int ? (int)x : 0); ArkadaslariGonder(); break;
                    case "kodKopyala": Clipboard.SetText(arkadaslar.Kodum); Gonder(new { tur = "tamam", mesaj = "Kodun kopyalandı, arkadaşına yolla." }); break;
                    case "arkadasEkle": string cevap = arkadaslar.Ekle(deger); ArkadaslariGonder(); Gonder(new { tur = "eklendi", mesaj = cevap }); break;
                    case "arkadasKabul": arkadaslar.Kabul(deger); ArkadaslariGonder(); break;
                    case "arkadasSil": arkadaslar.Sil(deger); if (sohbet == deger) sohbet = null; ArkadaslariGonder(); break;
                    case "davet": await DavetEt(deger, j.TryGetValue("zorla", out x) && x is bool && (bool)x); break;
                    case "katil": await Katil(deger); break;
                    case "davetSil": arkadaslar.DavetAl(deger); arkadaslar.DavetCevapla(deger, false); ArkadaslariGonder(); break;
                    case "sohbet": sohbet = deger; if (sohbet != null) Gonder(arkadaslar.Sohbet(sohbet)); break;
                    case "okundu": arkadaslar.Okundu(deger); Gonder(arkadaslar.Liste()); break;
                    case "mesaj": arkadaslar.MesajYaz(j.TryGetValue("kod", out x) ? x as string : null, deger); ArkadaslariGonder(); break;
                }
            }
            catch (Exception e) { Hata(o == null ? null : o.Id, e.Message); }
        }

        // Programı kalıcı yerine kopyalar, kısayolu oraya verir. İndirildiği klasör silinse de çalışır.
        static string Yerlesik { get { return Path.Combine(Program.Veri, "PEPI Client.exe"); } }
        static void Masaustu()
        {
            if (!string.Equals(Yerlesik, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, Yerlesik, true);
            Kisayol("PEPI Client", Yerlesik);
        }

        // Yeni indirilen client açılınca, kısayolun gösterdiği eski kopya da yenilenir.
        static void YerlesigiYenile()
        {
            try
            {
                if (!File.Exists(Yerlesik) || string.Equals(Yerlesik, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) return;
                if (new Version(FileVersionInfo.GetVersionInfo(Yerlesik).FileVersion) < new Version(Application.ProductVersion)) File.Copy(Application.ExecutablePath, Yerlesik, true);
            }
            catch { }
        }

        static string KisayolYolu(string ad) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ad + ".lnk"); }
        static dynamic KisayolAc(string ad)
        {
            dynamic kabuk = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            return kabuk.CreateShortcut(KisayolYolu(ad));
        }
        static string KisayolHedefi(string ad)
        {
            if (!File.Exists(KisayolYolu(ad))) return null;
            try { return (string)KisayolAc(ad).TargetPath; } catch { return null; }
        }
        static void Kisayol(string ad, string hedef)
        {
            dynamic l = KisayolAc(ad);
            l.TargetPath = hedef;
            l.WorkingDirectory = Path.GetDirectoryName(hedef);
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
        string adres;
        readonly bool hizli;
        Yukleme yukleme;
        bool tam, davetli;

        // a boşsa pencere kendi exe'sinde, client olmadan çalışıyordur.
        public OyunPenceresi(AnaPencere a, Oyun o, string url, bool cabuk)
        {
            ana = a; oyun = o; adres = url; hizli = cabuk;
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

        protected override void WndProc(ref Message m)
        {
            if (ana == null && m.Msg == Program.GosterMesaji && m.Msg != 0) OneGel();
            base.WndProc(ref m);
        }

        void LinkAc(string url) { if (ana != null) ana.LinkAc(url); else Ortak.DisariAc(url); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (ana == null && oyun.Iptal != null) oyun.Iptal.Cancel();
            base.OnFormClosing(e);
        }

        // Kendi exe'sinde: oyun yoksa indirir, varsa yenisine bakar. Hat yavaşsa eldeki sürümle açılır.
        async Task Hazirla()
        {
            bool kurulu = Kutuphane.Kurulu(oyun) != null;
            yukleme = new Yukleme(oyun) { Dock = DockStyle.Fill };
            Controls.Add(yukleme);
            yukleme.BringToFront();
            if (kurulu && (hizli || !Kutuphane.AyarAcik("otomatik"))) return;
            if (kurulu)
            {
                var bak = Kutuphane.SurumeBak(oyun);
                if (await Task.WhenAny(bak, Task.Delay(5000)) != bak || !Kutuphane.GuncellemeVar(oyun, Kutuphane.Kurulu(oyun))) return;
            }
            while (true)
            {
                string hata;
                try { await Kutuphane.Kur(oyun, yukleme.Tazele); return; }
                catch (PepiHatasi h) { hata = h.Message; }
                if (Kutuphane.Kurulu(oyun) != null) return;
                if (IsDisposed || MessageBox.Show(this, hata, Text, MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry) throw new OperationCanceledException();
            }
        }

        public void OneGel() { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Maximized; Activate(); }

        // ---- davet: oyunların kendi oda düğmeleri kullanılır ----
        // Her çağrıda ya "oda KOD", ya "bekle", ya "yarista", ya "hata" döner; oda yoksa ilk çağrı odayı kurdurur.
        const string PmwOda = @"(() => { const s = k => document.querySelector(k), b = document.body, k = s('#mkroom');
            if (!b.classList.contains('ready') || !k) return 'bekle';
            if (b.classList.contains('online')) { window.pepiDavet = 0; const o = s('#rcode').textContent; return o ? 'oda ' + o : 'bekle'; }
            if (k.disabled) return 'bekle';
            if (window.pepiDavet) { window.pepiDavet = 0; return 'hata'; }
            window.pepiDavet = 1; k.click(); return 'bekle'; })()";
        const string KartOda = @"(zorla => { const p = window.PK;
            if (!p || !p.ready) return 'bekle';
            if (p.room) return p.room.up ? (window.pepiDavet = 0, 'oda ' + p.room.code) : 'bekle';
            if (window.pepiDavet) { window.pepiDavet = 0; return 'hata'; }
            const yaris = p.race && p.race.state !== 'end';
            if (yaris && !zorla) return 'yarista';
            window.pepiDavet = 1;
            if (p.race) { p.openRoom(); p.toRoom(); } else { p.go('net'); p.openRoom(); }
            return 'bekle'; })";
        // PMW linkten gelince kodu yazar ama düğmeye basılmasını bekler.
        const string PmwGir = @"(() => { let n = 0; const s = k => document.querySelector(k), t = setInterval(() => {
            if (++n > 600) return clearInterval(t);
            if (!document.body.classList.contains('ready')) return;
            clearInterval(t); s('#enter').click();
            const u = setInterval(() => { if (s('#enter').disabled) return; clearInterval(u);
                if (document.body.classList.contains('online')) s('#tabs [data-t=ana]').click(); }, 200);
        }, 200); })()";

        // Odanın kodu. Tek başına yarışın ortasındaysa ve zorla değilse null döner, çünkü oda kurmak yarışı bitirir.
        public async Task<string> OdaKodu(bool zorla)
        {
            for (var bitis = DateTime.UtcNow.AddSeconds(30); DateTime.UtcNow < bitis; await Task.Delay(300))
            {
                if (IsDisposed) throw new PepiHatasi(oyun.Ad + " kapandı.");
                if (web.CoreWebView2 == null) continue;
                string c = Kutuphane.Json.Deserialize<string>(await web.CoreWebView2.ExecuteScriptAsync(oyun.Id == "pmw" ? PmwOda : KartOda + (zorla ? "(true)" : "(false)"))) ?? "";
                if (c == "yarista") return null;
                if (c == "hata") break;
                if (System.Text.RegularExpressions.Regex.IsMatch(c, @"^oda [A-Z]{5}\z")) return c.Substring(4);
            }
            throw new PepiHatasi("Oda kurulamadı. İnternetini kontrol et ya da odayı oyunun içinden kurup tekrar davet et.");
        }

        public async void DaveteGit(string url)
        {
            adres = url;
            if (web.CoreWebView2 == null) { davetli = true; return; }
            try
            {
                await web.CoreWebView2.ExecuteScriptAsync("window.pepiGit = 1");
                if (IsDisposed) return;
                davetli = true;
                web.CoreWebView2.Navigate(url);
            }
            catch (Exception) { }      // pencere o sırada kapandı
        }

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
                if (ana == null) await Hazirla();
                if (IsDisposed) return;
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
                c.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith(oyun.Adres, StringComparison.OrdinalIgnoreCase)) { a.Cancel = true; LinkAc(a.Uri); } };
                c.NewWindowRequested += (s, a) => { a.Handled = true; LinkAc(a.Uri); };
                c.PermissionRequested += (s, a) => { a.State = a.PermissionKind == CoreWebView2PermissionKind.ClipboardRead ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Default; };
                c.ContainsFullScreenElementChanged += (s, a) => TamEkran(c.ContainsFullScreenElement);
                c.WindowCloseRequested += (s, a) => Close();
                c.DOMContentLoaded += async (s, a) => { if (davetli) { davetli = false; if (oyun.Id == "pmw") await c.ExecuteScriptAsync(PmwGir); } };
                if (yukleme != null) c.DOMContentLoaded += (s, a) => { if (yukleme != null) { yukleme.Dispose(); yukleme = null; web.Focus(); } };
                // PMW maçtayken sayfadan çıkmayı sorar. Davete katılan zaten karar verdi, ona sorulmaz. Oyundan önce kurulmalı, ilk kurulan önce çalışır.
                await c.AddScriptToExecuteOnDocumentCreatedAsync("addEventListener('beforeunload', e => { if (window.pepiGit) e.stopImmediatePropagation(); })");
                if (IsDisposed) return;
                c.Navigate(adres);
                web.Focus();
            }
            catch (ObjectDisposedException) { }
            catch (OperationCanceledException) { if (!IsDisposed) Close(); }
            catch (Exception h) { MessageBox.Show(this, oyun.Ad + " açılamadı.\n\n" + h.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); Close(); }
        }
    }

    // Oyunun kendi exe'sinde indirme ve güncelleme ekranı.
    class Yukleme : Control
    {
        readonly Oyun oyun;
        public Yukleme(Oyun o)
        {
            oyun = o;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(28, 16, 80);
        }

        public void Tazele() { if (!IsDisposed) Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float o = g.DpiX / 96f, en = Math.Min(460 * o, Width * .8f), x = (Width - en) / 2, y = Height / 2f;
            bool iniyor = oyun.Is == "indiriyor" && oyun.Toplam > 0;
            string yazi = iniyor ? "İndiriliyor, %" + oyun.Indi * 100 / oyun.Toplam : oyun.Is == "indiriyor" && oyun.Indi > 0 ? "İndiriliyor, " + (oyun.Indi >> 20) + " MB" : oyun.Is == "kuruyor" ? "Kuruluyor" : oyun.Is != "" ? "Dosyalara bakılıyor" : "Açılıyor";
            using (var buyuk = new Font("Segoe UI", 30, FontStyle.Bold))
            using (var kucuk = new Font("Segoe UI", 12))
            using (var gunes = new SolidBrush(Color.FromArgb(255, 162, 95)))
            using (var bos = new SolidBrush(Color.FromArgb(77, 52, 196)))
            using (var sis = new SolidBrush(Color.FromArgb(207, 195, 255)))
            {
                g.DrawString(oyun.Ad, buyuk, Brushes.White, x - 6 * o, y - 74 * o);
                g.FillRectangle(bos, x, y, en, 14 * o);
                if (iniyor) g.FillRectangle(gunes, x, y, en * oyun.Indi / oyun.Toplam, 14 * o);
                g.DrawString(yazi, kucuk, sis, x - 2 * o, y + 22 * o);
            }
        }
    }
}
