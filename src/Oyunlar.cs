// Oyun listesi, GitHub, indirme, kurma ve silme.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Pepi
{
    class PepiHatasi : Exception { public PepiHatasi(string m) : base(m) { } }

    class Oyun
    {
        public string Id, Ad, Repo, Adres;
        public bool Program;                 // true: kendi kurulumu olan Windows programı, false: web oyunu
        public string Exe;                   // web oyununun kendi exe'si varsa adı
        public Process Surec;                // client'ın açtığı exe
        // çalışma anı
        public string YeniSurum, YeniTarih;  // GitHub'daki son sürüm
        public string Is = "";               // "", "indiriyor", "kuruyor", "siliyor"
        public long Indi, Toplam;
        public bool Acik;
        public CancellationTokenSource Iptal;
    }

    class Kurulum
    {
        public string Surum, Tarih;
        public long Boyut;
        public Dictionary<string, string> Dosyalar;
    }

    static class Kutuphane
    {
        public static readonly Oyun[] Oyunlar = {
            new Oyun { Id = "arena", Ad = "Arena Game", Repo = "yagizdas/arena_game", Adres = "https://yagizdas.github.io/arena_game/", Exe = "Arena Game" },
            new Oyun { Id = "pmw", Ad = "PMW: Pepi Multiversal Warfare", Repo = "Badi-M/PEPI-MULTIVERSAL-WARFARE", Adres = "https://badi-m.github.io/PEPI-MULTIVERSAL-WARFARE/" },
            new Oyun { Id = "kart", Ad = "Pepi Kart", Repo = "Badi-M/PEPI-KART", Adres = "https://badi-m.github.io/PEPI-KART/" },
            new Oyun { Id = "drive", Ad = "PEPI: Drive", Repo = "yagizdas/pepi-drive", Adres = "https://yagizdas.github.io/pepi-drive/", Program = true },
            new Oyun { Id = "cark", Ad = "Son Kalan", Repo = "Badi-M/Sona-Kalan-Bana-Kal-r", Adres = "https://badi-m.github.io/Sona-Kalan-Bana-Kal-r/" },
            new Oyun { Id = "gg", Ad = "PEPI.GG", Repo = "Badi-M/MEMO-GG", Adres = "https://badi-m.github.io/MEMO-GG/" }
        };

        // Oyunun çalışması için gerekmeyen, sadece yapımcının işine yarayan dosyalar indirilmez.
        static readonly Regex Gereksiz = new Regex(@"^(src|assets|tests?|tools|kaynak|docs|dist|models|node_modules)/|(^|/)\.|^(README\.md|package(-lock)?\.json)$", RegexOptions.IgnoreCase);
        const string Kunye = "pepi-surum.json";
        const string DriveProgram = "PEPI Drive";
        const string DriveKurulum = "PEPI-Drive-Setup.exe";

        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static readonly HttpClient Http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        public static Dictionary<string, object> Ayar = new Dictionary<string, object>();

        static Kutuphane() { Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PEPI-Client"); }

        public static Oyun Bul(string id) { return Oyunlar.FirstOrDefault(o => o.Id == id); }

        // ---- ayarlar ----
        static string AyarDosyasi { get { return Path.Combine(Program.Veri, "ayarlar.json"); } }
        public static void AyarOku()
        {
            try { Ayar = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(AyarDosyasi)) ?? Ayar; } catch { }
        }
        public static void AyarYaz(string k, object v)
        {
            Ayar[k] = v;
            File.WriteAllText(AyarDosyasi, Json.Serialize(Ayar));
        }
        public static bool AyarAcik(string k) { object v; return !Ayar.TryGetValue(k, out v) || !(v is bool) || (bool)v; }
        public static string OyunKlasoru
        {
            get { object v; return Ayar.TryGetValue("klasor", out v) && v is string ? (string)v : Path.Combine(Program.Veri, "oyunlar"); }
        }
        public static string Klasor(Oyun o) { return Path.Combine(OyunKlasoru, o.Id); }

        // ---- oyunun kendi exe'si ----
        // Exe client'ın içinde gelir, oyunla birlikte klasöre konur. Dosyaları client ile paylaşır.
        public static string ExeYolu(Oyun o) { return Path.Combine(OyunKlasoru, o.Exe + ".exe"); }
        public static void ExeKoy(Oyun o)
        {
            if (o.Exe == null) return;
            byte[] b = Pepi.Program.Kaynak("exe/" + o.Exe + ".exe");
            string yol = ExeYolu(o);
            if (b == null || (File.Exists(yol) && File.ReadAllBytes(yol).SequenceEqual(b))) return;
            Directory.CreateDirectory(OyunKlasoru);
            File.WriteAllBytes(yol, b);
        }
        // Oyun açıkken ya da dosyaları değişirken bu dosya kilitli durur, client ile exe birbirinin işini bozmaz.
        public static FileStream Kilitle(Oyun o)
        {
            try { return new FileStream(Path.Combine(Pepi.Program.Veri, o.Id + ".kilit"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { return null; }
        }
        public static bool ExeAcik(Oyun o)
        {
            if (o.Surec != null)
            {
                if (!o.Surec.HasExited) return true;
                o.Surec.Dispose(); o.Surec = null;
            }
            using (var k = Kilitle(o)) return k == null;
        }

        // ---- kurulu mu ----
        public static Kurulum Kurulu(Oyun o)
        {
            if (o.Program) return DriveKurulu();
            try
            {
                string k = Klasor(o);
                if (!File.Exists(Path.Combine(k, "index.html"))) return null;
                return Json.Deserialize<Kurulum>(File.ReadAllText(Path.Combine(k, Kunye)));
            }
            catch { return null; }
        }

        static RegistryKey DriveKaydi()
        {
            const string yol = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (var kok in new[] { Registry.CurrentUser, Registry.LocalMachine })
                using (var k = kok.OpenSubKey(yol))
                {
                    if (k == null) continue;
                    foreach (var ad in k.GetSubKeyNames())
                    {
                        RegistryKey a = null;
                        try { a = k.OpenSubKey(ad); } catch { }
                        if (a == null) continue;
                        var gorunen = a.GetValue("DisplayName") as string;
                        if (gorunen != null && gorunen.StartsWith(DriveProgram)) return a;
                        a.Dispose();
                    }
                }
            return null;
        }

        static string TirnakIci(string s)
        {
            var m = Regex.Match(s ?? "", "^\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        public static string DriveExe()
        {
            using (var a = DriveKaydi())
            {
                if (a == null) return null;
                var kaldir = TirnakIci(a.GetValue("UninstallString") as string);
                if (kaldir == null) return null;
                var exe = Path.Combine(Path.GetDirectoryName(kaldir), DriveProgram + ".exe");
                return File.Exists(exe) ? exe : null;
            }
        }

        static Kurulum DriveKurulu()
        {
            if (DriveExe() == null) return null;
            using (var a = DriveKaydi())
            {
                object kb = a.GetValue("EstimatedSize");
                return new Kurulum { Surum = a.GetValue("DisplayVersion") as string, Boyut = kb is int ? (long)(int)kb * 1024 : 0 };
            }
        }

        public static bool DriveAcik()
        {
            var p = Process.GetProcessesByName(DriveProgram);
            foreach (var x in p) x.Dispose();
            return p.Length > 0;
        }

        public static bool GuncellemeVar(Oyun o, Kurulum k)
        {
            if (k == null || o.YeniSurum == null) return false;
            if (!o.Program) return k.Surum != o.YeniSurum;
            Version a, b;
            return Version.TryParse(k.Surum, out a) && Version.TryParse(o.YeniSurum, out b) && b > a;
        }

        // ---- ağ ----
        // Cevaplar diske yazılır, internet yokken son bilinen görünür.
        // api.github.com girişsiz saatte 60 istek verir. O yüzden sürüm ve notlar sınırı olmayan github.com sayfalarından okunur,
        // api sadece kurarken kullanılır ve o da cevap vermezse yedek yol vardır.
        public class Cevap { public string Metin; public bool Canli; }

        static string OnbellekYolu(string url)
        {
            using (var sha = SHA1.Create())
                return Path.Combine(Program.Veri, "onbellek", BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "").ToLowerInvariant());
        }

        public static async Task<Cevap> Metin(string url)
        {
            string yol = OnbellekYolu(url), eski = null, etag = null;
            try { eski = File.ReadAllText(yol); etag = File.ReadAllText(yol + ".etag"); } catch { }
            try
            {
                using (var sure = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                using (var istek = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (eski != null && etag != null) istek.Headers.TryAddWithoutValidation("If-None-Match", etag);
                    using (var c = await Http.SendAsync(istek, sure.Token))
                    {
                        if (c.StatusCode == HttpStatusCode.NotModified) return new Cevap { Metin = eski, Canli = true };
                        if (c.IsSuccessStatusCode)
                        {
                            string t = Encoding.UTF8.GetString(await c.Content.ReadAsByteArrayAsync());
                            Directory.CreateDirectory(Path.GetDirectoryName(yol));
                            File.Delete(yol + ".etag");
                            File.WriteAllText(yol, t);
                            IEnumerable<string> e;
                            if (c.Headers.TryGetValues("ETag", out e)) File.WriteAllText(yol + ".etag", e.First());
                            return new Cevap { Metin = t, Canli = true };
                        }
                        return new Cevap { Metin = eski, Canli = c.StatusCode == HttpStatusCode.NotFound };
                    }
                }
            }
            catch (Exception) { return new Cevap { Metin = eski, Canli = false }; }
        }

        static string Api(Oyun o, string yol) { return "https://api.github.com/repos/" + o.Repo + "/" + yol; }
        static string Yazi(object o, params string[] yol)
        {
            foreach (var y in yol)
            {
                var d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(y, out o)) return null;
            }
            return o as string;
        }
        static object[] Dizi(string json) { return Json.DeserializeObject(json) as object[] ?? new object[0]; }

        // Son sürümü öğrenir, yama notları için commit listesini döndürür.
        public static async Task<Cevap> SurumeBak(Oyun o)
        {
            var c = await Metin("https://github.com/" + o.Repo + "/commits/main.atom");
            var l = new List<object>();
            if (c.Metin != null)
                try
                {
                    XNamespace a = "http://www.w3.org/2005/Atom";
                    foreach (var x in XDocument.Parse(c.Metin).Root.Elements(a + "entry"))
                    {
                        string sha = ((string)x.Element(a + "id") ?? "").Split('/').Last(), tarih = (string)x.Element(a + "updated");
                        if (!Regex.IsMatch(sha, "^[0-9a-f]{40,64}$")) continue;
                        // Başlık uzunsa kısaltılmış gelir, tam yazı içerikte.
                        string tam = WebUtility.HtmlDecode(Regex.Replace((string)x.Element(a + "content") ?? "", "<[^>]*>", "")).Trim();
                        if (tam == "") tam = ((string)x.Element(a + "title") ?? "").Trim();
                        if (l.Count == 0 && !o.Program) { o.YeniSurum = sha; o.YeniTarih = tarih; }
                        l.Add(new { sha, commit = new { message = tam, committer = new { date = tarih } } });
                    }
                }
                catch (System.Xml.XmlException) { c.Canli = false; }
            if (o.Program)
                try
                {
                    // Bu adres son sürümün sayfasına yönlendirir, sürüm numarası adresin sonunda.
                    using (var sure = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                    using (var r = await Http.GetAsync("https://github.com/" + o.Repo + "/releases/latest", HttpCompletionOption.ResponseHeadersRead, sure.Token))
                    {
                        var m = Regex.Match(r.RequestMessage.RequestUri.AbsolutePath, "/releases/tag/v?([0-9.]+)$");
                        if (m.Success) o.YeniSurum = m.Groups[1].Value;
                    }
                }
                catch (HttpRequestException) { }
                catch (OperationCanceledException) { }
            return new Cevap { Metin = l.Count > 0 ? Json.Serialize(l) : null, Canli = c.Canli };
        }

        // Dosyayı parça parça indirir, inen her parçayı haber verir.
        // Parçalar arka planda gelir, ekrana saniyede en çok 10 kez haber verilir. Yoksa pencereyi çizmek indirmeyi yavaşlatır.
        static async Task Indir(string url, string hedef, Action<int> geldi, CancellationToken dur)
        {
            int gelen = 0;
            var indirme = Task.Run(() => Akit(url, hedef, n => Interlocked.Add(ref gelen, n), dur));
            while (await Task.WhenAny(indirme, Task.Delay(100)) != indirme) geldi(Interlocked.Exchange(ref gelen, 0));
            await indirme;
            geldi(Interlocked.Exchange(ref gelen, 0));
        }

        static async Task Akit(string url, string hedef, Action<int> geldi, CancellationToken dur)
        {
            using (var c = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, dur))
            {
                if (!c.IsSuccessStatusCode) throw new PepiHatasi("GitHub dosyayı vermedi (" + (int)c.StatusCode + "). Biraz sonra tekrar dene.");
                Directory.CreateDirectory(Path.GetDirectoryName(hedef));
                using (var a = await c.Content.ReadAsStreamAsync())
                using (var y = File.Create(hedef))
                {
                    var tampon = new byte[1 << 16];
                    while (true)
                    {
                        // Hat sessizce kopunca sonsuza kadar bekleme.
                        var oku = a.ReadAsync(tampon, 0, tampon.Length, dur);
                        if (await Task.WhenAny(oku, Task.Delay(30000, dur)) != oku)
                        {
                            dur.ThrowIfCancellationRequested();
                            throw new PepiHatasi("Bağlantı durdu. İnternetini kontrol edip tekrar dene.");
                        }
                        int n = await oku;
                        if (n == 0) break;
                        await y.WriteAsync(tampon, 0, n, dur);
                        geldi(n);
                    }
                }
            }
        }

        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
        static string GitOzeti(string dosya)
        {
            using (var sha = SHA1.Create())
            using (var f = File.OpenRead(dosya))
            {
                var bas = Encoding.ASCII.GetBytes("blob " + f.Length + "\0");
                sha.TransformBlock(bas, 0, bas.Length, null, 0);
                var t = new byte[1 << 16];
                int n;
                while ((n = f.Read(t, 0, t.Length)) > 0) sha.TransformBlock(t, 0, n, null, 0);
                sha.TransformFinalBlock(t, 0, 0);
                return Hex(sha.Hash);
            }
        }

        static void YerVarMi(string klasor, long gerek)
        {
            var d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(klasor)));
            if (d.AvailableFreeSpace < gerek + (200L << 20))
                throw new PepiHatasi(d.Name + " diskinde yer kalmamış. En az " + ((gerek >> 20) + 200) + " MB boş yer lazım.");
        }

        // ---- kur / güncelle ----
        public static async Task Kur(Oyun o, Action haber)
        {
            o.Iptal = new CancellationTokenSource();
            o.Is = "indiriyor"; o.Indi = 0; o.Toplam = 0; haber();
            try
            {
                if (o.Program) await DriveKur(o, haber, o.Iptal.Token);
                else { await WebKur(o, haber, o.Iptal.Token); ExeKoy(o); }
            }
            catch (HttpRequestException) { throw new PepiHatasi("GitHub'a ulaşılamadı. İnternetini kontrol edip tekrar dene."); }
            finally { o.Is = ""; o.Iptal.Dispose(); o.Iptal = null; haber(); }
        }

        static async Task WebKur(Oyun o, Action haber, CancellationToken dur)
        {
            var cevap = await SurumeBak(o);
            if (!cevap.Canli || o.YeniSurum == null) throw new PepiHatasi("GitHub'a ulaşılamadı. İnternetini kontrol edip tekrar dene.");
            string surum = o.YeniSurum, tarih = o.YeniTarih;
            var agac = await Metin(Api(o, "git/trees/" + surum + "?recursive=1"));
            if (agac.Metin == null) { await ZipKur(o, surum, tarih, haber, dur); return; }

            string hedef = Klasor(o), yeni = hedef + ".yeni";
            var eski = Kurulu(o);
            string kok = Path.GetFullPath(yeni) + Path.DirectorySeparatorChar;
            var liste = new List<Tuple<string, string, long>>();
            foreach (var x in (object[])((Dictionary<string, object>)Json.DeserializeObject(agac.Metin))["tree"])
            {
                if (Yazi(x, "type") != "blob") continue;
                string yol = Yazi(x, "path");
                if (Gereksiz.IsMatch(yol)) continue;
                YolGuvenli(kok, yol);
                liste.Add(Tuple.Create(yol, Yazi(x, "sha"), Convert.ToInt64(((Dictionary<string, object>)x)["size"])));
            }
            if (!liste.Any(x => x.Item1 == "index.html")) throw new PepiHatasi("Repoda index.html yok, oyun kurulamadı.");

            // Değişmeyen dosya tekrar inmez.
            Func<Tuple<string, string, long>, bool> ayni = x =>
            {
                string s, d = Path.Combine(hedef, x.Item1);
                return eski != null && eski.Dosyalar != null && eski.Dosyalar.TryGetValue(x.Item1, out s) && s == x.Item2 && File.Exists(d) && GitOzeti(d) == s;
            };
            var kalan = new HashSet<string>(liste.Where(ayni).Select(x => x.Item1));
            o.Toplam = liste.Where(x => !kalan.Contains(x.Item1)).Sum(x => x.Item3);
            YerVarMi(OyunKlasoru, liste.Sum(x => x.Item3));
            haber();

            if (Directory.Exists(yeni)) Directory.Delete(yeni, true);
            Directory.CreateDirectory(yeni);
            try
            {
                foreach (var x in liste)
                {
                    string d = Path.Combine(yeni, x.Item1);
                    if (kalan.Contains(x.Item1))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(d));
                        File.Copy(Path.Combine(hedef, x.Item1), d);
                        continue;
                    }
                    string url = "https://raw.githubusercontent.com/" + o.Repo + "/" + surum + "/" + string.Join("/", x.Item1.Split('/').Select(Uri.EscapeDataString));
                    await Indir(url, d, n => { o.Indi += n; haber(); }, dur);
                    if (GitOzeti(d) != x.Item2) throw new PepiHatasi("İnen dosya bozuk çıktı (" + x.Item1 + "). Tekrar dene.");
                }
                o.Is = "kuruyor"; haber();
                Yerlestir(yeni, hedef, new Kurulum { Surum = surum, Tarih = tarih, Boyut = liste.Sum(x => x.Item3), Dosyalar = liste.ToDictionary(x => x.Item1, x => x.Item2) });
            }
            finally { try { if (Directory.Exists(yeni)) Directory.Delete(yeni, true); } catch { } }
        }

        static void YolGuvenli(string kok, string yol)
        {
            if (yol.IndexOfAny(new[] { ':', '\\' }) >= 0 || !Path.GetFullPath(Path.Combine(kok, yol)).StartsWith(kok, StringComparison.OrdinalIgnoreCase))
                throw new PepiHatasi("Repoda güvenli olmayan bir dosya adı var: " + yol);
        }

        static void Yerlestir(string yeni, string hedef, Kurulum k)
        {
            File.WriteAllText(Path.Combine(yeni, Kunye), Json.Serialize(k));
            if (Directory.Exists(hedef)) KlasorSil(hedef);
            Directory.Move(yeni, hedef);
        }

        // Yedek yol: dosya listesi alınamazsa reponun tamamı ZIP olarak iner, gerekenler çıkarılır.
        static async Task ZipKur(Oyun o, string surum, string tarih, Action haber, CancellationToken dur)
        {
            string hedef = Klasor(o), yeni = hedef + ".yeni", zip = Path.Combine(Program.Veri, "indirilen", o.Id + ".zip");
            string kok = Path.GetFullPath(yeni) + Path.DirectorySeparatorChar;
            YerVarMi(OyunKlasoru, 150L << 20);
            try
            {
                await Indir("https://codeload.github.com/" + o.Repo + "/zip/" + surum, zip, n => { o.Indi += n; haber(); }, dur);
                o.Is = "kuruyor"; haber();
                await Task.Run(() =>
                {
                    if (Directory.Exists(yeni)) Directory.Delete(yeni, true);
                    Directory.CreateDirectory(yeni);
                    var k = new Kurulum { Surum = surum, Tarih = tarih, Dosyalar = new Dictionary<string, string>() };
                    using (var z = ZipFile.OpenRead(zip))
                        foreach (var x in z.Entries)
                        {
                            // İlk klasör reponun adı.
                            string yol = x.FullName.Substring(x.FullName.IndexOf('/') + 1);
                            if (yol == "" || yol.EndsWith("/") || Gereksiz.IsMatch(yol)) continue;
                            YolGuvenli(kok, yol);
                            string d = Path.Combine(yeni, yol);
                            Directory.CreateDirectory(Path.GetDirectoryName(d));
                            x.ExtractToFile(d);
                            k.Dosyalar[yol] = GitOzeti(d);
                            k.Boyut += x.Length;
                        }
                    if (!k.Dosyalar.ContainsKey("index.html")) throw new PepiHatasi("Repoda index.html yok, oyun kurulamadı.");
                    Yerlestir(yeni, hedef, k);
                });
            }
            catch (InvalidDataException) { throw new PepiHatasi("İnen dosya bozuk çıktı. Tekrar dene."); }
            finally
            {
                try { File.Delete(zip); } catch { }
                try { if (Directory.Exists(yeni)) Directory.Delete(yeni, true); } catch { }
            }
        }

        static async Task DriveKur(Oyun o, Action haber, CancellationToken dur)
        {
            if (DriveAcik()) throw new PepiHatasi("PEPI: Drive açık. Önce oyunu kapat.");
            await SurumeBak(o);
            string url = null, ozet = null;
            var r = await Metin(Api(o, "releases/latest"));
            if (r.Canli && r.Metin != null)
            {
                var varlik = ((object[])((Dictionary<string, object>)Json.DeserializeObject(r.Metin))["assets"]).FirstOrDefault(x => Yazi(x, "name") == DriveKurulum) as Dictionary<string, object>;
                url = Yazi(varlik, "browser_download_url"); ozet = Yazi(varlik, "digest");
                if (varlik != null) o.Toplam = Convert.ToInt64(varlik["size"]);
            }
            else if (o.YeniSurum != null)
            {
                // Yedek yol: aynı bilgi sürüm sayfasındaki dosya listesinde de yazar. Boyut orada yuvarlak olduğu için yüzde gösterilmez.
                var s = await Metin("https://github.com/" + o.Repo + "/releases/expanded_assets/v" + o.YeniSurum);
                string yol = "/" + o.Repo + "/releases/download/v" + o.YeniSurum + "/" + DriveKurulum;
                int i = s.Metin == null ? -1 : s.Metin.IndexOf(yol, StringComparison.OrdinalIgnoreCase);
                var m = i < 0 ? Match.Empty : Regex.Match(s.Metin.Substring(i).Split(new[] { "</li>" }, StringSplitOptions.None)[0], "sha256:[0-9a-f]{64}");
                if (m.Success) { url = "https://github.com" + yol; ozet = m.Value; }
            }
            else throw new PepiHatasi("GitHub'a ulaşılamadı. İnternetini kontrol edip tekrar dene.");
            if (url == null || ozet == null || !ozet.StartsWith("sha256:") || !url.StartsWith("https://github.com/" + o.Repo + "/", StringComparison.OrdinalIgnoreCase))
                throw new PepiHatasi("Son sürümde " + DriveKurulum + " bulunamadı.");            YerVarMi(Program.Veri, Math.Max(o.Toplam, 110L << 20) * 5);
            haber();

            string dosya = Path.Combine(Program.Veri, "indirilen", DriveKurulum);
            try
            {
                await Indir(url, dosya, n => { o.Indi += n; haber(); }, dur);
                o.Is = "kuruyor"; haber();
                string inen = await Task.Run(() => { using (var s = SHA256.Create()) using (var f = File.OpenRead(dosya)) return Hex(s.ComputeHash(f)); });
                if ("sha256:" + inen != ozet.ToLowerInvariant()) throw new PepiHatasi("İnen kurulum dosyası GitHub'dakiyle aynı değil, çalıştırılmadı. Tekrar dene.");
                dur.ThrowIfCancellationRequested();
                using (var p = Process.Start(new ProcessStartInfo(dosya, "/S") { UseShellExecute = false }))
                    if (!await Task.Run(() => p.WaitForExit(300000))) throw new PepiHatasi("Kurulum çok uzun sürdü.");
                if (DriveExe() == null) throw new PepiHatasi("Kurulum bitti ama oyun bulunamadı. Antivirüs engellemiş olabilir.");
            }
            finally { try { File.Delete(dosya); } catch { } }
        }

        // ---- sil ----
        // Sadece client'ın kurduğu, içinde künye dosyası olan klasör silinir.
        static void KlasorSil(string k)
        {
            if (!File.Exists(Path.Combine(k, Kunye))) throw new PepiHatasi(k + " klasörünü client kurmamış, dokunulmadı.");
            Directory.Delete(k, true);
        }

        public static async Task Sil(Oyun o, Action haber)
        {
            o.Is = "siliyor"; haber();
            try
            {
                if (!o.Program) { string k = Klasor(o); await Task.Run(() => { if (o.Exe != null) File.Delete(ExeYolu(o)); KlasorSil(k); }); return; }
                if (DriveAcik()) throw new PepiHatasi("PEPI: Drive açık. Önce oyunu kapat.");
                string kaldir;
                using (var a = DriveKaydi()) kaldir = a == null ? null : TirnakIci(a.GetValue("UninstallString") as string);
                if (kaldir == null || !File.Exists(kaldir)) throw new PepiHatasi("Kaldırma programı bulunamadı.");
                using (Process.Start(new ProcessStartInfo(kaldir, "/currentuser /S") { UseShellExecute = false })) { }
                // Kaldırıcı kendini kopyalayıp hemen kapanır, gerçekten bitene kadar bak.
                for (int i = 0; i < 90 && DriveExe() != null; i++) await Task.Delay(1000);
                if (DriveExe() != null) throw new PepiHatasi("Oyun kaldırılamadı. Windows Ayarlar > Uygulamalar'dan dene.");
            }
            catch (UnauthorizedAccessException) { throw new PepiHatasi("Dosyalara erişilemedi, silinemedi. Oyunu kapatıp tekrar dene."); }
            catch (IOException) { throw new PepiHatasi("Dosyalar kullanımda, silinemedi. Oyunu kapatıp tekrar dene."); }
            finally { o.Is = ""; haber(); }
        }

        // Oyun klasörünü değiştirir, kurulu web oyunlarını yanında taşır.
        public static async Task Tasi(string secilen)
        {
            string yeni = Path.Combine(secilen, "PEPI Oyunları"), eski = OyunKlasoru;
            if (string.Equals(Path.GetFullPath(yeni), Path.GetFullPath(eski), StringComparison.OrdinalIgnoreCase)) return;
            var kurulu = Oyunlar.Where(o => !o.Program && Kurulu(o) != null).ToArray();
            await Task.Run(() =>
            {
                Directory.CreateDirectory(yeni);
                foreach (var o in kurulu)
                {
                    string a = Path.Combine(eski, o.Id), b = Path.Combine(yeni, o.Id);
                    if (Directory.Exists(b)) KlasorSil(b);
                    foreach (var f in Directory.GetFiles(a, "*", SearchOption.AllDirectories))
                    {
                        string h = Path.Combine(b, f.Substring(a.Length + 1));
                        Directory.CreateDirectory(Path.GetDirectoryName(h));
                        File.Copy(f, h);
                    }
                }
            });
            AyarYaz("klasor", yeni);
            await Task.Run(() =>
            {
                foreach (var o in kurulu)
                    try { ExeKoy(o); if (o.Exe != null) File.Delete(Path.Combine(eski, o.Exe + ".exe")); KlasorSil(Path.Combine(eski, o.Id)); } catch { }
            });
        }

        // Oyunun gerçek adresine gelen isteğe diskteki dosyayı bulur.
        public static string DosyaBul(Oyun o, string url)
        {
            string yol = Uri.UnescapeDataString(new Uri(url).AbsolutePath), on = Uri.UnescapeDataString(new Uri(o.Adres).AbsolutePath);
            if (!yol.StartsWith(on, StringComparison.Ordinal)) return null;
            yol = yol.Substring(on.Length);
            if (yol == "" || yol.EndsWith("/")) yol += "index.html";
            string kok = Path.GetFullPath(Klasor(o)) + Path.DirectorySeparatorChar, d;
            try { d = Path.GetFullPath(Path.Combine(kok, yol)); } catch { return null; }
            return d.StartsWith(kok, StringComparison.OrdinalIgnoreCase) && File.Exists(d) ? d : null;
        }
    }
}
