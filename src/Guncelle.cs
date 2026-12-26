// PEPI Client'ın kendini güncellemesi: yeni sürümü GitHub'dan indirir, çalışan exe'nin yerine koyar. Bir sonraki açılışta yeni sürüm gelir.
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pepi
{
    static class Guncelle
    {
        const string Adres = "https://github.com/Badi-M/pepi-client/releases/";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        static bool suruyor;

        static Guncelle() { Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PEPI-Client"); }

        // Exe açıkken dosyası değişir, o yüzden sürüm ve yer en başta bir kere okunur.
        public static readonly string Exe = Application.ExecutablePath;
        public static readonly Version Surum = new Version(FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion);
        public static string Hazir;   // yerine kondu, client yeniden açılınca gelecek sürüm
        public static string Elle;    // indi ama klasöre yazılamadı, kullanıcının kendisi indirmesi gereken sürüm

        public static string Yazi { get { return Surum.ToString(3); } }

        static string Eski { get { return Exe + ".eski"; } }

        // Bir önceki sürümden kalan dosyayı siler.
        public static void Temizle()
        {
            foreach (var y in new[] { Eski, Exe + ".yeni" }) try { File.Delete(y); } catch { }
        }

        // Yeni bir şey olduysa true döner. İnternet yoksa ya da indirme yarım kalırsa sessizce bir sonraki bakışı bekler.
        public static async Task<bool> Bak()
        {
            if (suruyor || Hazir != null) return false;
            suruyor = true;
            try
            {
                string yeni;
                using (var r = await Http.GetAsync(Adres + "latest", HttpCompletionOption.ResponseHeadersRead))
                {
                    var m = Regex.Match(r.RequestMessage.RequestUri.AbsolutePath, "/releases/tag/v([0-9]+\\.[0-9]+\\.[0-9]+)$");
                    if (!m.Success) return false;
                    yeni = m.Groups[1].Value;
                }
                if (new Version(yeni + ".0") <= Surum) return false;

                string inen = Path.Combine(Program.Veri, "guncelle", "PEPI-Client.exe");
                if (!Uygun(inen, yeni))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(inen));
                    using (var r = await Http.GetAsync(Adres + "download/v" + yeni + "/PEPI-Client.exe", HttpCompletionOption.ResponseHeadersRead))
                    {
                        if (!r.IsSuccessStatusCode) return false;
                        using (var a = await r.Content.ReadAsStreamAsync())
                        using (var y = File.Create(inen)) await a.CopyToAsync(y);
                        long? boy = r.Content.Headers.ContentLength;
                        if (boy != null && new FileInfo(inen).Length != boy) { File.Delete(inen); return false; }
                    }
                    if (!Uygun(inen, yeni)) { File.Delete(inen); return false; }
                }

                try { await Task.Run(() => YerineKoy(inen)); }
                catch (Exception e)
                {
                    if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                    bool ilk = Elle != yeni;
                    Elle = yeni;
                    return ilk;
                }
                Hazir = yeni; Elle = null;
                try { File.Delete(inen); } catch { }
                return true;
            }
            catch (HttpRequestException) { return false; }
            catch (OperationCanceledException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally { suruyor = false; }
        }

        // İnen dosya gerçekten beklenen sürümün client'ı mı?
        static bool Uygun(string yol, string surum)
        {
            if (!File.Exists(yol)) return false;
            var b = FileVersionInfo.GetVersionInfo(yol);
            return b.FileVersion == surum + ".0" && b.ProductName == "PEPI Client";
        }

        // Windows çalışan exe'yi sildirmez ama adını değiştirtir. Yenisi konamazsa eskisi yerine döner.
        static void YerineKoy(string inen)
        {
            string yeni = Exe + ".yeni";
            File.Copy(inen, yeni, true);
            File.Delete(Eski);
            File.Move(Exe, Eski);
            try { File.Move(yeni, Exe); }
            catch { File.Move(Eski, Exe); throw; }
        }

        public static void YenidenAc()
        {
            Process.Start(new ProcessStartInfo(Exe, "--veri \"" + Program.Veri + "\" --bekle " + Process.GetCurrentProcess().Id) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) }).Dispose();
        }

        // Yeniden açılırken eski client'ın kapanmasını bekler.
        public static void Bekle(string kimlik)
        {
            int id;
            if (!int.TryParse(kimlik, out id)) return;
            try { using (var p = Process.GetProcessById(id)) p.WaitForExit(15000); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }
    }
}
