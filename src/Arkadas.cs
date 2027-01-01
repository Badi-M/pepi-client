// Profil, arkadaşlar ve mesajlar. Hepsi bu bilgisayarda arkadaslar.json dosyasında durur, üyelik ve kendi sunucumuz yoktur.
//
// Herkesin bir anahtarı vardır, arkadaş kodu bu anahtarın özetidir. İki arkadaş birbirinin anahtarını bilince ortak bir sır çıkar,
// aralarındaki her şey onunla şifrelenir. Mesaj, karşı taraf "aldım" diyene kadar gönderenin bilgisayarında bekler ve yeniden yollanır.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Pepi
{
    class Ileti
    {
        public string Id, Yazi;
        public long T;
        public bool Ben, Gitti;                 // Gitti: karşı taraf aldığını söyledi
        [ScriptIgnore] public DateTime Yollandi;
    }

    class Davet
    {
        public string Id, Oyun, Oda;
        public DateTime Zaman, Yollandi;
        public bool Ulasti;
    }

    class Dost
    {
        public string Kod, Ad, Anahtar;
        public int Renk;
        // giden: istek attım. gelen: istek attı. dost: arkadaşız. red: isteğini sildim. silindi: arkadaşlıktan çıkardım, haberi olunca kalkar.
        public string Durum;
        public long Z, Son;                     // son paketin sırası, en son görüldüğü an
        public int Okunmamis;
        public List<Ileti> Mesajlar = new List<Ileti>();
        [ScriptIgnore] public Kanal Giden, Gelen;
        [ScriptIgnore] public DateTime Duyuldu;
        [ScriptIgnore] public bool Acik;
        [ScriptIgnore] public string Oyun;
        [ScriptIgnore] public bool DavetBilir;  // client'ı oyun davetini tanıyacak kadar yeni
        [ScriptIgnore] public Davet Davetim, Davet;     // benim yolladığım, bana gelen
        [ScriptIgnore] public string SonDavet;  // en son gelen davetin kimliği, aynısı ikinci kez gösterilmez
    }

    class Profil
    {
        public string Ad, Ozel, Anahtar;
        public int Renk;
        public long Z;
        public List<Dost> Dostlar = new List<Dost>();
    }

    // Tek yönlü şifreli yol. Konunun adı da sırdan türer, dışarıdan bakan kimin kiminle konuştuğunu göremez.
    class Kanal
    {
        public readonly string Konu;
        readonly byte[] sifre, imza;

        public Kanal(byte[] sir, string kimden)
        {
            Konu = "pepi-client/1/" + BitConverter.ToString(Turet(sir, "konu " + kimden), 0, 16).Replace("-", "").ToLowerInvariant();
            sifre = Turet(sir, "sifre " + kimden);
            imza = Turet(sir, "imza " + kimden);
        }

        public static byte[] Turet(byte[] sir, string ne) { using (var h = new HMACSHA256(sir)) return h.ComputeHash(Encoding.UTF8.GetBytes(ne)); }

        public static bool Ayni(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int f = 0;
            for (int i = 0; i < a.Length; i++) f |= a[i] ^ b[i];
            return f == 0;
        }

        public byte[] Kapat(object o)
        {
            byte[] d = Encoding.UTF8.GetBytes(Kutuphane.Json.Serialize(o));
            using (var a = Aes.Create())
            {
                a.Key = sifre; a.GenerateIV();
                byte[] s;
                using (var c = a.CreateEncryptor()) s = a.IV.Concat(c.TransformFinalBlock(d, 0, d.Length)).ToArray();
                using (var h = new HMACSHA256(imza)) return s.Concat(h.ComputeHash(s)).ToArray();
            }
        }

        public Dictionary<string, object> Ac(byte[] b)
        {
            if (b.Length < 64 || b.Length > 128 * 1024) return null;
            int n = b.Length - 32;
            using (var h = new HMACSHA256(imza)) if (!Ayni(h.ComputeHash(b, 0, n), b.Skip(n).ToArray())) return null;
            using (var a = Aes.Create())
            {
                a.Key = sifre; a.IV = b.Take(16).ToArray();
                using (var c = a.CreateDecryptor())
                    return Kutuphane.Json.DeserializeObject(Encoding.UTF8.GetString(c.TransformFinalBlock(b, 16, n - 16))) as Dictionary<string, object>;
            }
        }
    }

    class Arkadaslik
    {
        const string Harfler = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";   // karışan I, L, O, U yok
        const int YaziSiniri = 500, AdSiniri = 20, GecmisSiniri = 300, BekleyenSiniri = 100, IstekSiniri = 20, DostSiniri = 100, RenkSayisi = 6;
        static readonly TimeSpan Selamlasma = TimeSpan.FromSeconds(25), Kaybolma = TimeSpan.FromSeconds(70), Tekrar = TimeSpan.FromSeconds(8);

        // Odaya linkle girilebilen ve client penceresinde açılan oyunlar.
        public static readonly string[] DavetOyunlari = { "pmw", "kart" };
        static readonly TimeSpan DavetBekleme = TimeSpan.FromSeconds(60), DavetOmru = TimeSpan.FromMinutes(10);

        readonly string dosya;
        readonly List<Mqtt> hatlar = new List<Mqtt>();
        readonly System.Windows.Forms.Timer saat = new System.Windows.Forms.Timer { Interval = 2000 };
        Profil ben;
        string kod, oyun;
        Kanal kutum;
        DateTime sonSelam = DateTime.MinValue;

        public Action Degisti;                  // liste, durum ya da mesajlar değişti
        public Action<Dost, string> MesajGeldi, IstekGeldi;
        public Action<Dost> DavetGeldi;
        public Action<Dost, bool> DavetCevabi;

        public Arkadaslik(string veri)
        {
            dosya = Path.Combine(veri, "arkadaslar.json");
            saat.Tick += delegate { Yokla(); };
        }

        public bool Bagli { get { return hatlar.Any(h => h.Bagli); } }

        // ---- dosya ----
        // Kimlik bu dosyada durur, bozulursa arkadaşlar da gider. O yüzden önce yanına yazılır, eskisi yedek kalır.
        static Profil Oku(string yol)
        {
            try
            {
                var p = Kutuphane.Json.Deserialize<Profil>(File.ReadAllText(yol));
                if (p == null || p.Ozel == null || p.Anahtar == null || p.Dostlar == null) return null;
                using (AnahtarAc(p)) { }
                foreach (var d in p.Dostlar) if (d.Mesajlar == null) d.Mesajlar = new List<Ileti>();
                return p;
            }
            catch (Exception) { return null; }
        }

        void Yaz()
        {
            if (ben == null) return;
            string yeni = dosya + ".yeni";
            File.WriteAllText(yeni, Kutuphane.Json.Serialize(ben));
            if (File.Exists(dosya)) File.Replace(yeni, dosya, dosya + ".yedek"); else File.Move(yeni, dosya);
        }

        // Arka planda çağrılan yerlerde disk hatası (dolu disk, virüs programı) bağlantıyı durdurmasın.
        void SessizYaz() { try { Yaz(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // ---- anahtarlar ----
        static ECDiffieHellman AnahtarAc(Profil p)
        {
            byte[] q = Convert.FromBase64String(p.Anahtar);
            return ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = Convert.FromBase64String(p.Ozel), Q = Nokta(q) });
        }
        static ECPoint Nokta(byte[] q)
        {
            if (q.Length != 64) throw new CryptographicException();
            return new ECPoint { X = q.Take(32).ToArray(), Y = q.Skip(32).ToArray() };
        }
        byte[] OrtakSir(string anahtar)
        {
            using (var b = AnahtarAc(ben))
            using (var o = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = Nokta(Convert.FromBase64String(anahtar)) }))
                return b.DeriveKeyFromHash(o.PublicKey, HashAlgorithmName.SHA256);
        }

        // Kodun son harfi denetim harfidir, yanlış yazılan kod baştan yakalanır.
        static char Denetim(string k) { using (var s = SHA256.Create()) return Harfler[s.ComputeHash(Encoding.ASCII.GetBytes("pepi " + k))[0] & 31]; }
        static string KodBul(byte[] anahtar)
        {
            byte[] o; using (var s = SHA256.Create()) o = s.ComputeHash(anahtar);
            var k = new StringBuilder();
            for (int i = 0; i < 15; i++) { int b = i * 5; k.Append(Harfler[(o[b / 8] << 8 | o[b / 8 + 1]) >> (11 - b % 8) & 31]); }
            return k.ToString() + Denetim(k.ToString());
        }
        public static string KodOku(string s)
        {
            var k = new string((s ?? "").ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1').Replace('İ', '1').Replace('ı', '1').Where(c => Harfler.IndexOf(c) >= 0).ToArray());
            return k.Length == 16 && Denetim(k.Substring(0, 15)) == k[15] ? k : null;
        }
        static string KodYaz(string k) { return Regex.Replace(k, "(.{4})(?=.)", "$1-"); }

        // İstekler, kodu bilen herkesin yazabildiği bu kutuya düşer. Kodu bilmeyen ne kutuyu bulur ne içini okur.
        static Kanal Kutu(string k) { using (var s = SHA256.Create()) return new Kanal(s.ComputeHash(Encoding.ASCII.GetBytes("pepi-client kutu " + k)), "kutu"); }

        // ---- yazılar ----
        static string Temiz(object o, int sinir)
        {
            var s = Regex.Replace(o as string ?? "", @"[\p{Cc}\p{Zl}\p{Zp}\u200e\u200f\u202a-\u202e\u2066-\u2069]+", " ").Trim();
            if (s.Length > sinir) s = s.Substring(0, char.IsHighSurrogate(s[sinir - 1]) ? sinir - 1 : sinir);
            return s;
        }
        static object Al(Dictionary<string, object> j, string k) { object v; return j.TryGetValue(k, out v) ? v : null; }
        static int RenkOku(object o) { return o is int && (int)o >= 0 && (int)o < RenkSayisi ? (int)o : 0; }
        static long Simdi() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        // ---- başlangıç ve bitiş ----
        // Profil yoksa hiçbir yere bağlanılmaz.
        public void Basla()
        {
            ben = Oku(dosya) ?? Oku(dosya + ".yedek");
            if (ben == null && File.Exists(dosya)) try { File.Copy(dosya, dosya + ".bozuk", true); } catch (IOException) { }
            if (ben != null) Baglan();
        }

        void Baglan()
        {
            kod = KodBul(Convert.FromBase64String(ben.Anahtar));
            kutum = Kutu(kod);
            // İkisine birden bağlanılır: biri kapalıysa ya da bir ağda engelliyse öbürü çalışır.
            foreach (var a in Sunucular())
            {
                var h = new Mqtt(a);
                h.Geldi = (konu, b) => { try { Geldi(konu, b); } catch (Exception) { } };   // yabancıdan gelen bozuk paket client'ı düşürmesin
                h.Degisti = () => { if (h.Bagli) Selamla(true); if (Degisti != null) Degisti(); };
                h.Abone(kutum.Konu);
                hatlar.Add(h);
            }
            foreach (var d in ben.Dostlar.ToArray()) try { KanalAc(d); } catch (Exception) { ben.Dostlar.Remove(d); }
            foreach (var h in hatlar) h.Basla();
            saat.Start();
        }

        static string[] Sunucular()
        {
            // Denemek için: PEPI_MQTT=ws://localhost:1884
            var s = Environment.GetEnvironmentVariable("PEPI_MQTT");
            return !string.IsNullOrEmpty(s) ? s.Split(',') : new[] { "wss://broker.hivemq.com:8884/mqtt", "wss://broker.emqx.io:8084/mqtt" };
        }

        public void Kapat()
        {
            saat.Stop();
            if (ben == null) return;
            var l = ben.Dostlar.Where(d => d.Durum == "dost").Select(d => Yolla(d, new Dictionary<string, object> { { "t", "kapandi" } })).ToArray();
            try { Task.WaitAll(l, 1500); } catch (AggregateException) { }
            SessizYaz();
            foreach (var h in hatlar) h.Kapat();
        }

        // ---- yollar ----
        void KanalAc(Dost d)
        {
            if (d.Anahtar == null || d.Gelen != null || (d.Durum != "dost" && d.Durum != "silindi")) return;
            byte[] sir = OrtakSir(d.Anahtar);
            d.Giden = new Kanal(sir, kod); d.Gelen = new Kanal(sir, d.Kod);
            foreach (var h in hatlar) h.Abone(d.Gelen.Konu);
        }
        void KanalKapat(Dost d)
        {
            if (d.Gelen != null) foreach (var h in hatlar) h.Birak(d.Gelen.Konu);
            d.Giden = d.Gelen = null; d.Acik = false; d.Oyun = null; d.Davet = d.Davetim = null;
        }
        void Kaldir(Dost d) { KanalKapat(d); ben.Dostlar.Remove(d); }

        // Her paketin sırası bir öncekinden büyüktür. İki sunucudan gelen aynı paket ve eski paketlerin tekrarı böyle elenir.
        long YeniZ() { return ben.Z = Math.Max(ben.Z + 1, Simdi()); }

        Task Yolla(Dost d, Dictionary<string, object> o) { return d.Giden == null ? Task.FromResult(0) : Yolla(d.Giden, o); }
        Task Yolla(Kanal k, Dictionary<string, object> o)
        {
            o["z"] = YeniZ();
            byte[] b = k.Kapat(o);
            return Task.WhenAll(hatlar.Select(h => h.Yolla(k.Konu, b)));
        }

        // "yeni" karşı taraftan hemen cevap ister, böylece yeni açılan client 25 saniye beklemez.
        void DurumYolla(Dost d, bool yeni) { Yolla(d, new Dictionary<string, object> { { "t", "durum" }, { "ad", ben.Ad }, { "renk", ben.Renk }, { "oyun", oyun }, { "yeni", yeni }, { "davet", true } }); }
        void IstekYolla(string kime, byte[] kanit)
        {
            Yolla(Kutu(kime), new Dictionary<string, object> { { "t", "selam" }, { "anahtar", ben.Anahtar }, { "ad", ben.Ad }, { "renk", ben.Renk }, { "kanit", kanit == null ? null : Convert.ToBase64String(kanit) } });
        }
        byte[] Kanit(string anahtar, string kimden, string kime) { return Kanal.Turet(OrtakSir(anahtar), "kabul " + kimden + " " + kime); }
        void KabulYolla(Dost d) { IstekYolla(d.Kod, Kanit(d.Anahtar, kod, d.Kod)); }

        void Selamla(bool yeni)
        {
            sonSelam = DateTime.UtcNow;
            foreach (var d in ben.Dostlar)
                if (d.Durum == "dost") DurumYolla(d, yeni);
                else if (d.Durum == "giden") IstekYolla(d.Kod, null);
        }

        void Yokla()
        {
            var t = DateTime.UtcNow;
            bool degisti = false;
            if (Bagli && t - sonSelam > Selamlasma) Selamla(false);
            foreach (var d in ben.Dostlar)
            {
                if (d.Acik && t - d.Duyuldu > Kaybolma) { d.Acik = false; d.Oyun = null; d.Davet = null; degisti = true; }
                if (d.Davet != null && t - d.Davet.Zaman > DavetOmru) { d.Davet = null; degisti = true; }
                if (d.Davetim != null && t - d.Davetim.Zaman > DavetBekleme) { d.Davetim = null; degisti = true; }
                if (d.Davetim != null && !d.Davetim.Ulasti && t - d.Davetim.Yollandi > Tekrar) DavetYolla(d);
                if (d.Acik) BekleyenleriYolla(d);
            }
            if (degisti && Degisti != null) Degisti();
        }

        void BekleyenleriYolla(Dost d)
        {
            var t = DateTime.UtcNow;
            var l = d.Mesajlar.Where(m => m.Ben && !m.Gitti).Take(20).ToArray();
            if (l.Length == 0 || l.All(m => t - m.Yollandi < Tekrar)) return;
            foreach (var m in l) m.Yollandi = t;
            Yolla(d, new Dictionary<string, object> { { "t", "mesaj" }, { "l", l.Select(m => new Dictionary<string, object> { { "id", m.Id }, { "y", m.Yazi }, { "za", m.T } }).ToArray() } });
        }

        void DavetYolla(Dost d)
        {
            d.Davetim.Yollandi = DateTime.UtcNow;
            Yolla(d, new Dictionary<string, object> { { "t", "davet" }, { "id", d.Davetim.Id }, { "oyun", d.Davetim.Oyun }, { "oda", d.Davetim.Oda } });
        }

        // ---- gelenler ----
        void Geldi(string konu, byte[] b)
        {
            if (konu == kutum.Konu) { var s = kutum.Ac(b); if (s != null && Al(s, "t") as string == "selam") Selam(s); return; }
            var d = ben.Dostlar.FirstOrDefault(x => x.Gelen != null && x.Gelen.Konu == konu);
            var j = d == null ? null : d.Gelen.Ac(b);
            if (j == null) return;
            long z = Convert.ToInt64(Al(j, "z"));
            if (z <= d.Z) return;
            d.Z = z;
            string tur = Al(j, "t") as string;
            if (d.Durum == "silindi" && tur != "sil") { if (tur != "kapandi") Yolla(d, new Dictionary<string, object> { { "t", "sil" } }); return; }
            if (tur == "sil")
            {
                // Beni çıkaran kişi haberim olduğunu bilsin, o da kaydı kaldırsın. İkimiz de çıkardıysak cevap gerekmez.
                if (d.Durum == "dost") Yolla(d, new Dictionary<string, object> { { "t", "sil" } });
                Kaldir(d); SessizYaz();
                if (Degisti != null) Degisti();
                return;
            }
            d.Duyuldu = DateTime.UtcNow; d.Son = Simdi();

            bool degisti = !d.Acik && tur != "kapandi";
            d.Acik = tur != "kapandi";
            if (tur == "kapandi") { d.Oyun = null; d.Davet = null; degisti = true; SessizYaz(); }
            else if (tur == "durum")
            {
                string ad = Temiz(Al(j, "ad"), AdSiniri), o = Temiz(Al(j, "oyun"), 20);
                int renk = RenkOku(Al(j, "renk"));
                if (ad == "") ad = d.Ad;
                if (o == "") o = null;
                d.DavetBilir = Al(j, "davet") is bool && (bool)Al(j, "davet");
                if (d.Davet != null && d.Davet.Oyun != o) { d.Davet = null; degisti = true; }      // çağıran oyundan çıkmış
                if (ad != d.Ad || renk != d.Renk || o != d.Oyun) { d.Ad = ad; d.Renk = renk; d.Oyun = o; degisti = true; }
                if (Al(j, "yeni") is bool && (bool)Al(j, "yeni"))
                {
                    DurumYolla(d, false);
                    foreach (var m in d.Mesajlar) m.Yollandi = DateTime.MinValue;
                }
            }
            else if (tur == "mesaj")
            {
                var alinan = new List<string>();
                Ileti son = null;
                foreach (var x in (Al(j, "l") as object[] ?? new object[0]).Take(50).OfType<Dictionary<string, object>>())
                {
                    string id = Al(x, "id") as string, y = Temiz(Al(x, "y"), YaziSiniri);
                    if (id == null || !Regex.IsMatch(id, "^[0-9a-f]{32}$")) continue;
                    alinan.Add(id);
                    if (y == "" || d.Mesajlar.Any(m => !m.Ben && m.Id == id)) continue;
                    son = new Ileti { Id = id, Yazi = y, T = Math.Min(Convert.ToInt64(Al(x, "za")), Simdi()) };
                    d.Mesajlar.Add(son); d.Okunmamis++;
                }
                if (son != null) { Kirp(d); Yaz(); degisti = true; }      // önce diske, sonra "aldım"
                if (alinan.Count > 0) Yolla(d, new Dictionary<string, object> { { "t", "aldim" }, { "l", alinan.ToArray() } });
                if (son != null && MesajGeldi != null) MesajGeldi(d, son.Yazi);
            }
            else if (tur == "aldim")
            {
                var l = (Al(j, "l") as object[] ?? new object[0]).OfType<string>().ToArray();
                foreach (var m in d.Mesajlar.Where(m => m.Ben && !m.Gitti && l.Contains(m.Id))) { m.Gitti = true; degisti = true; }
                if (degisti) SessizYaz();
            }
            else if (tur == "davet")
            {
                string id = Al(j, "id") as string, o = Al(j, "oyun") as string, oda = Al(j, "oda") as string;
                if (id == null || !Regex.IsMatch(id, "^[0-9a-f]{32}\\z") || oda == null || !Regex.IsMatch(oda, "^[A-Z]{5}\\z") || !DavetOyunlari.Contains(o)) return;
                Yolla(d, new Dictionary<string, object> { { "t", "davetUlasti" }, { "id", id } });
                if (id != d.SonDavet)
                {
                    d.SonDavet = id; d.DavetBilir = true;
                    d.Davet = new Davet { Id = id, Oyun = o, Oda = oda, Zaman = DateTime.UtcNow };
                    degisti = true;
                    if (DavetGeldi != null) DavetGeldi(d);
                }
            }
            else if (tur == "davetUlasti") { if (d.Davetim != null && d.Davetim.Id == Al(j, "id") as string) d.Davetim.Ulasti = true; }
            else if (tur == "davetCevap")
            {
                d.Davetim = null; degisti = true;
                if (DavetCevabi != null) DavetCevabi(d, Al(j, "geliyor") is bool && (bool)Al(j, "geliyor"));
            }
            if (d.Acik) BekleyenleriYolla(d);
            if (degisti && Degisti != null) Degisti();
        }

        void Selam(Dictionary<string, object> j)
        {
            string anahtar = Al(j, "anahtar") as string, kanit = Al(j, "kanit") as string, ad = Temiz(Al(j, "ad"), AdSiniri);
            if (anahtar == null || ad == "") return;
            string kimden = KodBul(Convert.FromBase64String(anahtar));
            if (kimden == kod) return;
            byte[] beklenen = Kanit(anahtar, kimden, kod);       // bozuk anahtar burada elenir
            var d = ben.Dostlar.FirstOrDefault(x => x.Kod == kimden);

            if (kanit != null)
            {
                if (!Kanal.Ayni(Convert.FromBase64String(kanit), beklenen)) return;
                if (d != null && d.Durum == "giden") { d.Ad = ad; d.Renk = RenkOku(Al(j, "renk")); DostOl(d, anahtar); }
                else if (d == null || d.Durum == "red")
                    // İsteğimi geri almıştım, kabul sonradan geldi: arkadaş olmadığımızı bilsin.
                    Yolla(new Kanal(OrtakSir(anahtar), kod), new Dictionary<string, object> { { "t", "sil" } });
                return;
            }

            if (d != null && d.Durum == "red") return;
            if (d != null && d.Durum == "dost") { KabulYolla(d); return; }
            if (d != null && d.Durum == "giden") { d.Ad = ad; d.Renk = RenkOku(Al(j, "renk")); DostOl(d, anahtar); KabulYolla(d); return; }
            bool yeni = d == null || d.Durum == "silindi";
            if (yeni && ben.Dostlar.Count(x => x.Durum == "gelen") >= IstekSiniri) return;
            if (d == null) ben.Dostlar.Add(d = new Dost { Kod = kimden });
            else if (!yeni && d.Ad == ad && d.Renk == RenkOku(Al(j, "renk"))) return;
            KanalKapat(d);
            d.Durum = "gelen"; d.Anahtar = anahtar; d.Ad = ad; d.Renk = RenkOku(Al(j, "renk"));
            SessizYaz();
            if (yeni && IstekGeldi != null) IstekGeldi(d, ad);
            if (Degisti != null) Degisti();
        }

        void DostOl(Dost d, string anahtar)
        {
            d.Anahtar = anahtar; d.Durum = "dost";
            KanalAc(d);
            SessizYaz();
            DurumYolla(d, true);
            if (Degisti != null) Degisti();
        }

        void Kirp(Dost d)
        {
            for (int i = 0, fazla = d.Mesajlar.Count - GecmisSiniri; fazla > 0 && i < d.Mesajlar.Count; )
                if (d.Mesajlar[i].Ben && !d.Mesajlar[i].Gitti) i++; else { d.Mesajlar.RemoveAt(i); fazla--; }
        }

        // ---- arayüzden gelenler ----
        Dost Bul(string k)
        {
            var d = ben == null ? null : ben.Dostlar.FirstOrDefault(x => x.Kod == k);
            if (d == null) throw new PepiHatasi("Bu kişi artık listende değil.");
            return d;
        }

        public void ProfilYaz(string ad, int renk)
        {
            ad = Temiz(ad, AdSiniri);
            if (ad == "") throw new PepiHatasi("Bir ad yaz.");
            bool ilk = ben == null;
            if (ilk)
                using (var e = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256))
                {
                    var p = e.ExportParameters(true);
                    ben = new Profil { Ozel = Convert.ToBase64String(p.D), Anahtar = Convert.ToBase64String(p.Q.X.Concat(p.Q.Y).ToArray()) };
                }
            ben.Ad = ad; ben.Renk = RenkOku(renk);
            try { Yaz(); } catch { if (ilk) ben = null; throw; }
            if (ilk) Baglan(); else Selamla(false);
        }

        // Kodu kopyalanacak haliyle verir.
        public string Kodum { get { return kod == null ? "" : KodYaz(kod); } }

        public string Ekle(string yazilan)
        {
            if (ben == null) throw new PepiHatasi("Önce profilini oluştur.");
            string k = KodOku(yazilan);
            if (k == null) throw new PepiHatasi("Kod yanlış. 16 harf ve rakamın hepsini kontrol et.");
            if (k == kod) throw new PepiHatasi("Bu senin kendi kodun. Arkadaşının kodunu yaz.");
            var d = ben.Dostlar.FirstOrDefault(x => x.Kod == k);
            if (d != null && d.Durum == "dost") throw new PepiHatasi(d.Ad + " zaten arkadaşın.");
            if (d != null && d.Durum == "giden") throw new PepiHatasi("Bu koda zaten istek attın, cevabı bekleniyor.");
            if (d != null && d.Durum == "gelen") { Kabul(k); return d.Ad + " artık arkadaşın."; }
            if (ben.Dostlar.Count(x => x.Durum == "dost" || x.Durum == "giden") >= DostSiniri) throw new PepiHatasi("En çok " + DostSiniri + " arkadaş ekleyebilirsin.");
            if (d != null) Kaldir(d);
            ben.Dostlar.Add(new Dost { Kod = k, Durum = "giden" });
            Yaz();
            IstekYolla(k, null);
            return "İstek yollandı. Arkadaşının client'ı kapalıysa açınca görür.";
        }

        public void Kabul(string k)
        {
            var d = Bul(k);
            if (d.Durum != "gelen") return;
            DostOl(d, d.Anahtar);
            KabulYolla(d);
        }

        public void Sil(string k)
        {
            var d = Bul(k);
            if (d.Durum == "dost") { d.Durum = "silindi"; d.Mesajlar.Clear(); d.Okunmamis = 0; Yolla(d, new Dictionary<string, object> { { "t", "sil" } }); }
            else if (d.Durum == "gelen") d.Durum = "red";
            else if (d.Durum == "giden") Kaldir(d);
            Yaz();
        }

        public void MesajYaz(string k, string yazi)
        {
            var d = Bul(k);
            yazi = Temiz(yazi, YaziSiniri);
            if (d.Durum != "dost" || yazi == "") return;
            if (d.Mesajlar.Count(m => m.Ben && !m.Gitti) >= BekleyenSiniri) throw new PepiHatasi(d.Ad + " için bekleyen çok mesaj var. O client'ını açınca gidecekler.");
            var i = new Ileti { Id = Guid.NewGuid().ToString("N"), Yazi = yazi, T = Simdi(), Ben = true };
            d.Mesajlar.Add(i);
            Kirp(d);
            Yaz();
            if (d.Acik) BekleyenleriYolla(d);
        }

        // ---- oyun daveti ----
        // Oda kurulmadan önce bakılır, boşuna oda açılmasın.
        public void DavetOlurMu(string k)
        {
            var d = Bul(k);
            if (d.Durum != "dost" || !d.Acik || !Bagli) throw new PepiHatasi(d.Ad + " şu an çevrimiçi değil.");
            if (!d.DavetBilir) throw new PepiHatasi(d.Ad + " eski client kullanıyor, davet göremez. Client'ını yeniden başlatırsa güncellenir.");
        }

        public void DavetEt(string k, string hangi, string oda)
        {
            DavetOlurMu(k);
            var d = Bul(k);
            d.Davetim = new Davet { Id = Guid.NewGuid().ToString("N"), Oyun = hangi, Oda = oda, Zaman = DateTime.UtcNow };
            DavetYolla(d);
        }

        // Gelen daveti listeden alır. Oyun inemezse GeriKoy ile yerine döner.
        public Davet DavetAl(string k)
        {
            var d = Bul(k);
            var v = d.Davet;
            if (v == null) throw new PepiHatasi("Bu davetin süresi geçti.");
            d.Davet = null;
            return v;
        }
        public void DavetGeriKoy(string k, Davet v)
        {
            var d = ben.Dostlar.FirstOrDefault(x => x.Kod == k && x.Durum == "dost");
            if (d != null && d.Acik && d.Davet == null) d.Davet = v;
        }
        public void DavetCevapla(string k, bool geliyor)
        {
            var d = ben.Dostlar.FirstOrDefault(x => x.Kod == k);
            if (d != null) Yolla(d, new Dictionary<string, object> { { "t", "davetCevap" }, { "geliyor", geliyor } });
        }

        public void Okundu(string k)
        {
            var d = Bul(k);
            if (d.Okunmamis == 0) return;
            d.Okunmamis = 0;
            SessizYaz();
        }

        public void OyunDegisti(string id)
        {
            if (id == oyun) return;
            oyun = id;
            if (ben == null) return;
            foreach (var d in ben.Dostlar) d.Davetim = null;       // eski oyuna çağrı geçersiz
            Selamla(false);
        }

        // ---- arayüze gidenler ----
        public object Liste()
        {
            return new
            {
                tur = "dostlar", bagli = Bagli, davetOyunu = DavetOyunlari.Contains(oyun) ? oyun : null,
                ben = ben == null ? null : new { ad = ben.Ad, renk = ben.Renk, kod = KodYaz(kod) },
                liste = ben == null ? new object[0] : ben.Dostlar.Where(d => d.Durum == "dost" || d.Durum == "gelen" || d.Durum == "giden").Select(d => (object)new
                {
                    kod = d.Kod, kodYazi = KodYaz(d.Kod), ad = d.Ad, renk = d.Renk, durum = d.Durum, acik = d.Acik, oyun = d.Oyun, son = d.Son, okunmamis = d.Okunmamis, davet = d.Davet == null ? null : d.Davet.Oyun, cagrildi = d.Davetim != null,
                    sonMesaj = d.Mesajlar.Count == 0 ? 0 : d.Mesajlar[d.Mesajlar.Count - 1].T
                }).ToArray()
            };
        }

        public object Sohbet(string k)
        {
            var d = ben == null ? null : ben.Dostlar.FirstOrDefault(x => x.Kod == k && x.Durum == "dost");
            return new { tur = "sohbet", kod = k, mesajlar = d == null ? new object[0] : d.Mesajlar.Select(m => (object)new { yazi = m.Yazi, t = m.T, ben = m.Ben, gitti = m.Gitti }).ToArray() };
        }
    }
}
