// Arkadaşların birbirini bulduğu bağlantı: herkese açık MQTT sunucusuna WebSocket ile bağlanır. Oyunların online odaları da aynı sunucuları kullanır.
// Buradan geçen her şey Arkadas.cs içinde şifrelenir, sunucu ne yazıldığını okuyamaz.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pepi
{
    class Mqtt
    {
        const int EnBuyuk = 256 * 1024;
        readonly Uri adres;
        readonly SynchronizationContext ekran;
        readonly HashSet<string> konular = new HashSet<string>();
        readonly SemaphoreSlim sira = new SemaphoreSlim(1, 1);
        readonly CancellationTokenSource bitti = new CancellationTokenSource();
        ClientWebSocket hat;
        int paketNo;
        long sonDuyma;

        public volatile bool Bagli;
        public Action Degisti;                   // bağlandı ya da koptu
        public Action<string, byte[]> Geldi;     // konu, içerik

        // Olaylar, nesneyi kuran pencerenin iş parçacığında çalışır.
        public Mqtt(string url) { adres = new Uri(url); ekran = SynchronizationContext.Current; }

        public void Basla() { Task.Run(() => Dongu()); }
        public void Kapat() { bitti.Cancel(); var h = hat; if (h != null) try { h.Abort(); } catch { } }

        async Task Dongu()
        {
            int bekle = 2000;
            var zar = new Random(Guid.NewGuid().GetHashCode());
            while (!bitti.IsCancellationRequested)
            {
                bool oldu = false;
                try { oldu = await Bagla(); }
                catch (Exception) { }
                if (Bagli) { Bagli = false; Haber(); }
                bekle = oldu ? 2000 : Math.Min(bekle * 2, 60000);
                try { await Task.Delay(bekle + zar.Next(1000), bitti.Token); } catch (OperationCanceledException) { }
            }
        }

        void Haber() { ekran.Post(delegate { if (Degisti != null && !bitti.IsCancellationRequested) Degisti(); }, null); }

        // Bağlantı kopana kadar sürer. Sunucu en az bir kere kabul ettiyse true döner.
        async Task<bool> Bagla()
        {
            using (var h = new ClientWebSocket())
            using (var kopar = CancellationTokenSource.CreateLinkedTokenSource(bitti.Token))
            {
                h.Options.AddSubProtocol("mqtt");
                kopar.CancelAfter(15000);
                await h.ConnectAsync(adres, kopar.Token);
                var ad = "pepi" + Guid.NewGuid().ToString("N").Substring(0, 16);
                var g = new List<byte>(Yazi("MQTT")) { 4, 2, 0, 60 };
                g.AddRange(Yazi(ad));
                await Gonder(h, 0x10, g.ToArray(), kopar.Token);

                var birikmis = new MemoryStream();
                var tampon = new byte[16384];
                bool kabul = false;
                try
                {
                    while (true)
                    {
                        var r = await h.ReceiveAsync(new ArraySegment<byte>(tampon), kopar.Token);
                        if (r.MessageType == WebSocketMessageType.Close) return kabul;
                        Interlocked.Exchange(ref sonDuyma, DateTime.UtcNow.Ticks);
                        birikmis.Write(tampon, 0, r.Count);
                        if (birikmis.Length > EnBuyuk) return kabul;
                        byte[] b = birikmis.ToArray();
                        int i = 0, tur; byte[] govde;
                        while (Ayir(b, ref i, out tur, out govde))
                        {
                            if (tur >> 4 == 2)
                            {
                                if (govde.Length < 2 || govde[1] != 0) return false;
                                kabul = true;
                                kopar.CancelAfter(Timeout.Infinite);
                                string[] hepsi;
                                lock (konular) { hat = h; hepsi = konular.ToArray(); }
                                foreach (var k in hepsi) await Gonder(h, 0x82, AboneGovdesi(k), kopar.Token);
                                Bagli = true; Haber();
                                var nabiz = Nabiz(h, kopar);
                            }
                            else if (tur >> 4 == 3 && govde.Length >= 2)
                            {
                                int u = govde[0] << 8 | govde[1], bas = 2 + u + ((tur & 6) != 0 ? 2 : 0);
                                if (bas > govde.Length) continue;
                                string konu = Encoding.UTF8.GetString(govde, 2, u);
                                byte[] icerik = govde.Skip(bas).ToArray();
                                ekran.Post(delegate { if (Geldi != null && !bitti.IsCancellationRequested) Geldi(konu, icerik); }, null);
                            }
                        }
                        birikmis = new MemoryStream();
                        birikmis.Write(b, i, b.Length - i);
                    }
                }
                catch (Exception) { return kabul; }
                finally { lock (konular) if (hat == h) hat = null; kopar.Cancel(); }
            }
        }

        // Hat sessizce ölürse (uyku, kablo) bunu ping cevabının gelmemesinden anlar.
        async Task Nabiz(ClientWebSocket h, CancellationTokenSource kopar)
        {
            var dur = kopar.Token;
            try
            {
                while (true)
                {
                    await Task.Delay(25000, dur);
                    if (DateTime.UtcNow.Ticks - Interlocked.Read(ref sonDuyma) > TimeSpan.FromSeconds(65).Ticks) { h.Abort(); return; }
                    await Gonder(h, 0xC0, new byte[0], dur);
                }
            }
            catch (Exception) { }
        }

        static bool Ayir(byte[] b, ref int i, out int tur, out byte[] govde)
        {
            tur = 0; govde = null;
            int j = i + 1, boy = 0, kat = 0;
            while (true)
            {
                if (j >= b.Length) return false;
                if (kat > 21) throw new InvalidDataException();
                boy |= (b[j] & 127) << kat; kat += 7;
                if ((b[j++] & 128) == 0) break;
            }
            if (boy > EnBuyuk) throw new InvalidDataException();
            if (b.Length - j < boy) return false;
            tur = b[i];
            govde = new byte[boy];
            Array.Copy(b, j, govde, 0, boy);
            i = j + boy;
            return true;
        }

        static byte[] Yazi(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s), y = new byte[b.Length + 2];
            y[0] = (byte)(b.Length >> 8); y[1] = (byte)b.Length;
            b.CopyTo(y, 2);
            return y;
        }

        byte[] No() { int n = (Interlocked.Increment(ref paketNo) & 0x7fff) + 1; return new[] { (byte)(n >> 8), (byte)n }; }
        byte[] AboneGovdesi(string konu) { return No().Concat(Yazi(konu)).Concat(new byte[] { 0 }).ToArray(); }

        async Task Gonder(ClientWebSocket h, byte tur, byte[] govde, CancellationToken dur)
        {
            var p = new List<byte> { tur };
            int boy = govde.Length;
            do { int x = boy & 127; boy >>= 7; p.Add((byte)(boy > 0 ? x | 128 : x)); } while (boy > 0);
            p.AddRange(govde);
            await sira.WaitAsync(dur).ConfigureAwait(false);
            try { await h.SendAsync(new ArraySegment<byte>(p.ToArray()), WebSocketMessageType.Binary, true, dur).ConfigureAwait(false); }
            finally { sira.Release(); }
        }

        // Paketler verildikleri sırayla gider: alıcı, daha yenisini gördüğü paketi saymaz.
        Task kuyruk = Task.FromResult(0);
        Task Dene(byte tur, byte[] govde)
        {
            ClientWebSocket h;
            lock (konular) h = hat;
            if (h == null) return Task.FromResult(0);
            var once = kuyruk;
            return kuyruk = Task.Run(async () => { await once; try { await Gonder(h, tur, govde, bitti.Token); } catch (Exception) { } });
        }

        public void Abone(string konu)
        {
            lock (konular) if (!konular.Add(konu)) return;
            Dene(0x82, AboneGovdesi(konu));
        }
        public void Birak(string konu)
        {
            lock (konular) if (!konular.Remove(konu)) return;
            Dene(0xA2, No().Concat(Yazi(konu)).ToArray());
        }
        public Task Yolla(string konu, byte[] icerik) { return Dene(0x30, Yazi(konu).Concat(icerik).ToArray()); }
    }
}
