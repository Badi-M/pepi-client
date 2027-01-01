# PEPI Client

PEPI oyunlarını tek yerden indir, aç, güncelle ve sil. Yama notları da içinde.

**[Windows için indir (PEPI-Client.exe)](https://github.com/Badi-M/pepi-client/releases/latest/download/PEPI-Client.exe)**

Kurulum yok, inen dosyayı aç. Program imzasız olduğu için Windows uyarı gösterebilir: **Ek bilgi**, sonra **Yine de çalıştır**. Masaüstüne koymak için client'ta Ayarlar > **Kısayol koy**.

Windows 10 veya 11 (64 bit) ve Microsoft Edge WebView2 gerekir. WebView2 Windows 11'de hazır gelir.

## Oyunlar

- [Arena Game](https://github.com/yagizdas/arena_game)
- [PMW: Pepi Multiversal Warfare](https://github.com/Badi-M/PEPI-MULTIVERSAL-WARFARE)
- [P1 2026](https://github.com/Badi-M/PEPI-KART)
- [PEPI: Drive](https://github.com/yagizdas/pepi-drive)
- [Son Kalan](https://github.com/Badi-M/Sona-Kalan-Bana-Kal-r)
- [PEPI.GG](https://github.com/Badi-M/MEMO-GG)

Arena Game ve PEPI: Drive, [yagizdas](https://github.com/yagizdas) ve [Badi-M](https://github.com/Badi-M) ortak projeleri. Oyunlar bu repoda durmaz, client onları kendi repolarından indirir.

Arena Game kendi exe'siyle kurulur. **Arena Game.exe** client olmadan da açılır, kendini günceller ve oyun dosyaları yoksa indirir. Online odalar oyunun kendi bağlantısını kullanır, tarayıcıdan oynayanlarla aynı odaya girilir.

## Arkadaşlar

Client'taki **Arkadaşlar** sayfasında bir ad seçip profilini oluştur, kodunu arkadaşına yolla. O kabul edince kimin açık olduğunu ve ne oynadığını görür, mesajlaşırsınız.

- Üyelik ve şifre yok. Profil, arkadaşlar ve mesajlar bilgisayarındaki `%LOCALAPPDATA%\PEPI Client\arkadaslar.json` dosyasında durur. Dosya silinirse kodun da değişir. İçinde gizli anahtarın var, kimseye verme.
- Arkadaşın kapalıyken yazdığın mesaj sende bekler, ikiniz aynı anda açık olunca gider.
- PMW ya da P1 2026 açıkken arkadaşının yanındaki **Davet et** düğmesi onu odana çağırır, oda yoksa client kurar. O **Katıl** deyince oyun gerekirse iner, açılır ve doğrudan odaya girer. Client, oyunların kendi oda düğmelerini kullanır (`src/Pencereler.cs`, `PmwOda`, `KartOda`, `PmwGir`); oyunlarda bu kısımlar değişirse burası da değişmeli.
- Bağlantı, oyunların online odaları gibi herkese açık MQTT sunucularından (HiveMQ, EMQX) geçer. Mesajlar ve ne oynadığın uçtan uca şifrelidir. Profil oluşturmayan kimse bu sunuculara bağlanmaz.

## Derlemek

`derle.ps1` dosyasını PowerShell ile çalıştır. Windows'un içindeki C# derleyicisi yeter, başka kurulum gerekmez.

| Klasör | İçinde ne var |
| --- | --- |
| `src/` | program: indirme, kurma, silme, pencereler |
| `ui/` | arayüz: sayfalar, görünüm, resimler, yazı tipleri |
| `lib/` | Microsoft Edge WebView2 kütüphaneleri |

Önce `Arena Game.exe`, sonra onu içinde taşıyan `PEPI Client.exe` oluşur. Yeni sürüm için `src/Program.cs` içindeki sürümü yükselt, `surum.md` dosyasına ne değiştiğini yaz, pushla, sonra `v1.2.3` gibi bir etiket pushla. GitHub exe'yi derleyip yayınlar. 1.1.3 ve sonrası yeni sürümü kendisi indirir (`src/Guncelle.cs`), bir sonraki açılışta yenisi gelir.

## Telif

© 2026 [yagizdas](https://github.com/yagizdas) ve [Badi-M](https://github.com/Badi-M). Bütün hakları saklıdır. Aşağıdaki üçüncü taraf parçalar kendi lisanslarında kalır.

Yazı tipleri: Paytone One ve Alegreya Sans (SIL Open Font License). WebView2 kütüphaneleri Microsoft'undur.
