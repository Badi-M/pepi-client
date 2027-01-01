(() => {
const $ = (s, k = document) => k.querySelector(s), $$ = (s, k = document) => [...k.querySelectorAll(s)];
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => "&#" + c.charCodeAt(0) + ";");
const kopru = window.chrome?.webview;
const yolla = (k, ek) => kopru?.postMessage({ k, ...ek });

/* ---- oyunların tanıtımı ---- */
const OYUN = {
  arena: {
    ad: "Arena Game", resim: "img/arena.webp", telif: "yagizdas ve Badi-M",
    giris: "LoL usulü bir arena savaşı. Minyonlarınla yürü, kuleleri sırayla devir, rakibin üssünü yık.",
    oz: ["Botlara karşı tek başına ya da oda kurup linki atarak arkadaşlarınla", "Maç içinde augment kartları seçerek güçlen", "Buradan kurduğun odanın linki tarayıcıdan oynayan arkadaşında da açılır", "Arena Game.exe olarak kurulur, client olmadan da açılır ve kendini günceller"],
    tus: [["Sağ tık", "Yürü, rakibe tıklarsan vur"], ["Q W E R", "Yetenekler"], ["Shift + Q W E R", "Yetenek geliştir"], ["D ve F", "Işınlan, nefes al"], ["P", "Dükkân"], ["1 - 6", "Eşya kullan"], ["C", "Bütün statlar"], ["Tab", "Skor"], ["F11", "Tam ekran"]]
  },
  pmw: {
    ad: "PMW", resim: "img/pmw.webp",
    giris: "Pepi Multiversal Warfare: mahallede geçen hızlı ve saçma bir FPS. Yerden ışın kılıcı, toolgun ya da titan bul, ortalığı dağıt.",
    oz: ["Botlara karşı tek başına ya da oda kurup sekiz kişiye kadar arkadaşlarınla", "Pepi Royale: 24 kişi uçan limuzinden atlar, sandıkları açar, fırtınadan kaçar", "Bomba modu: bombayı kur ya da çöz, turlarda silah al, rütbe atla", "On üç mod, on iki harita, otuzdan çok özel silah, dört bot seviyesi", "Buradan kurduğun odanın linki tarayıcıdan oynayan arkadaşında da açılır"],
    tus: [["W A S D", "Koş"], ["Boşluk", "Zıpla, havada bir daha zıpla"], ["Shift", "Kay"], ["Sol tık", "Ateş et, vur"], ["Sağ tık", "Nişan ya da özel hareket"], ["1 - 8", "Silahlar"], ["9", "Özel silah"], ["E", "Al, sandık aç, bombayı kur ya da çöz"], ["G", "El bombası"], ["B", "Bomba modunda alışveriş"], ["M", "Pepi Royale'de harita"], ["T", "Kamera: gözünden ya da arkadan"], ["Tab", "Skor"], ["F11", "Tam ekran"]]
  },
  kart: {
    ad: "P1 2026", resim: "img/kart.webp",
    giris: "Dokuz pepi, on beş araç, üç pist. Pepini ve aracını ayrı seç, lastiğini koru, burnu kırmadan bitir.",
    oz: ["Botlara karşı tek başına ya da aynı ekranda dört kişiye kadar", "Her pepiye özel araç, altı da ekstra: Şantiye, Deney, Rün, Taksi...", "Burun ve kuyruk kırılır, lastik aşınır; pite girince yenilenir", "Kart modu da içinde: drift, takla, kestirme, terlik"],
    tus: [["W S", "Gaz, fren"], ["A D", "Direksiyon"], ["Boşluk", "Batarya; kartta zıpla ve drift"], ["F", "Pit çağır, lastik seç"], ["C", "Kamera"], ["E", "Eşya kullan"], ["Q", "Arkana bak"], ["Esc", "Mola"], ["Kumanda", "RT gaz, RB batarya ya da drift, X eşya"], ["F11", "Tam ekran"]]
  },
  drive: {
    ad: "PEPI: Drive", resim: "img/drive.webp", telif: "yagizdas ve Badi-M",
    giris: "Tek yol, tek hurda araba, ortada kimse yok. Arabayı çalıştır, yolun nereye çıktığını kendin gör.",
    oz: ["Tek başına ya da altı kişiye kadar: oda aç, beş harflik kodu arkadaşına ver", "Boş binaları yağmala, arabanı onar, hurda kaynakla", "Windows programı olarak kurulur, oyunun içi kendini günceller", "Oyunun dili İngilizce"],
    tus: [["W A S D", "Yürü, arabada sür"], ["F", "Arabaya bin, in"], ["E", "Arabada basılı tut: motoru çalıştır"], ["Sol tık", "Tut, çek, kullan"], ["Sağ tık", "Fırlat ya da nişan al"], ["1 - 4", "Cepler"], ["T", "Bagaja koy, emniyet kemeri"], ["F11", "Tam ekran"]]
  },
  cark: {
    ad: "Son Kalan", resim: "img/cark.webp", telif: "yagizdas ve Badi-M",
    giris: "\"Bu akşam ne oynuyoruz\" kavgasını bitiren çark. Her çevirişte biri elenir, son kalan oynanır.",
    oz: ["Kişi başı 1 ile 5 arası oyun yazma hakkı", "Oyunu kimin yazdığı ancak elenince açıklanır", "Sonraki turu, oyunu en son elenen kişi çevirir", "Elenişlere özel 3D sahneler, çark dönerken PEPI şarkıları"],
    tus: [["F11", "Tam ekran"]]
  },
  gg: {
    ad: "PEPI.GG", resim: "img/league.webp",
    giris: "Arena Game'in OP.GG'si. Maça girmeden önce kimi alacağına ve hangi itemleri dizeceğine buradan bak.",
    oz: ["Her karakter için önerilen build ve yetenek sırası", "Güç sıralaması: kim güçlü, kim kime karşı zorlanıyor", "Build yap: altı item seç, sonucu gör, linkini arkadaşına at"],
    tus: [["F11", "Tam ekran"]]
  }
};
const KAYNAK = { "Arena Game": "arena", "PMW": "pmw", "P1 2026": "kart", "PEPI: Drive": "drive", "Son Kalan": "cark", "League of Pepi": "gg", "PEPI.GG": "gg" };
const KARAKTER = { baris: "Barış", ikiz: "İkiz" };
const TUR = { guc: "Güçlendi", zayif: "Zayıfladı", yeni: "Yeni", duzen: "Değişti" };

/* ---- durum ---- */
let durum = null, sayfa = "ana", suzgec = "", bekleyen = null;
let haberler = [], commitler = {}, patch = null, uzakHaber = null, bakiyor = true;

/* ---- tarih ---- */
const AYLAR = ["ocak", "şubat", "mart", "nisan", "mayıs", "haziran", "temmuz", "ağustos", "eylül", "ekim", "kasım", "aralık"];
const trTarih = s => { const m = /^(\d+)\s+(\S+)\s+(\d{4})/.exec(s || ""), a = m ? AYLAR.indexOf(m[2].toLocaleLowerCase("tr")) : -1; return a < 0 ? null : new Date(+m[3], a, +m[1], 12); };
const gun = d => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
const zaman = d => {
  const f = Math.round((gun(new Date()) - gun(d)) / 864e5);
  return `<time>${f === 0 ? "bugün" : f === 1 ? "dün" : d.toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" })}</time>`;
};
const mb = b => b >= 1e7 ? Math.round(b / 1048576) + " MB" : (b / 1048576).toFixed(1).replace(".", ",") + " MB";

/* ---- notlar: site haberleri + Arena'nın yama listesi + commitler ---- */
const haberOku = l => (Array.isArray(l) ? l : []).map(h => ({
  oyun: KAYNAK[h.kaynak] || null, kaynak: String(h.kaynak || "PEPI"), t: new Date(h.tarih), baslik: String(h.baslik || ""), ozet: String(h.ozet || ""),
  madde: Array.isArray(h.madde) ? h.madde.map(m => ({ y: String(m) })) : [], resim: /^img\/[\w-]+\.webp$/.test(h.gorsel) ? h.gorsel : null,
  link: /^https:\/\//.test(h.link) ? h.link : null, yazi: h.yazi, haber: true
})).filter(h => h.baslik && !isNaN(h.t));

const patchOku = l => (Array.isArray(l) ? l : []).map((p, i) => {
  const t = trTarih(p.date); if (!t) return null;
  t.setMinutes(-i);
  return {
    oyun: "arena", kaynak: "Arena Game", t, baslik: `${p.name}: ${p.title}`, ozet: "", resim: "img/arena-menu.webp",
    madde: (Array.isArray(p.notes) ? p.notes : []).map(([kim, tur, y]) => ({
      kim: kim ? KARAKTER[kim] || kim[0].toLocaleUpperCase("tr") + kim.slice(1) : null, tur: TUR[tur] ? tur : null, y: String(y) }))
  };
}).filter(Boolean);

const BOS = /^(merge\b|add files via upload|rename |delete |create |update readme)/i;
/* PEPI: Drive'ın commit başlıkları olduğu gibi gösterilmez, oyunun sonunu ele veriyorlar. Her başlık genel bir cümleye çevrilir, aynı cümle bir günde bir kere yazılır. */
const DRIVE_SON = /ending|machine|bomb|\bwell\b|limbo|nuke|colossus|out there|\bloop\b|death|search light/i, DRIVE_GEC = /^merge\b|skill|readme|copyright|source|credits/i;
const DRIVE_NOT = [
  [/\bcars?\b|engine|wiper|\bgear\b|weld|crash/i, "New cars and car updates"], [/casino|shop|hospital|depot|side road|places?\b/i, "New places along the road"],
  [/radio|sound|music|volume/i, "Better sounds and radio"], [/friends?\b|players?\b|\bsix\b|\bping\b/i, "Better multiplayer"], [/cargo|ropes?\b/i, "New cargo"],
  [/fight|shoot|guns?\b|kick|creature|gorilla/i, "Fighting and creature updates"], [/\blook\b|frames|fps|light|paint/i, "Better looks and performance"], [/menu|screen|character/i, "Menu updates"]
];
const driveNotlari = l => {
  const s = new Set();
  for (const y of l) {
    if (DRIVE_GEC.test(y)) continue;
    if (DRIVE_SON.test(y)) { s.add(/\bending\b/i.test(y) ? "New ending" : "Ending reworked"); continue; }
    const b = DRIVE_NOT.filter(([r]) => r.test(y)); if (b.length) b.forEach(([, m]) => s.add(m)); else s.add("Small fixes");
  }
  return [...s];
};
const commitOku = (oyun, metin) => {
  let l; try { l = JSON.parse(metin); } catch { return []; }
  if (!Array.isArray(l)) return [];
  const gunler = new Map();
  for (const c of l) {
    const d = new Date(c.commit?.committer?.date), y = String(c.commit?.message || "").split("\n")[0].trim();
    if (isNaN(d) || !y || BOS.test(y)) continue;
    const g = gun(d); if (!gunler.has(g)) gunler.set(g, { d, m: [] });
    gunler.get(g).m.push({ y });
  }
  if (oyun === "drive") for (const g of gunler.values()) g.m = driveNotlari(g.m.map(x => x.y)).map(y => ({ y }));
  return [...gunler.values()].filter(g => g.m.length).map(({ d, m }) => ({
    oyun, kaynak: OYUN[oyun].ad, t: d, resim: oyun === "drive" ? "img/drive-menu.webp" : OYUN[oyun].resim,
    baslik: `${d.toLocaleDateString("tr-TR", { day: "numeric", month: "long" })} güncellemesi`,
    ozet: oyun === "drive" ? "Yapımcının kendi notları, İngilizce." : "", madde: m
  }));
};
const hepsi = () => {
  // Arena yamaları hem sitede hem oyunun kendi listesinde yazıyor, oyununki daha ayrıntılı: aynı yama bir kere çıkar.
  const yama = n => /Yama (\d+(?:\.\d+)*)/.exec(n.baslik)?.[1], arena = patchOku(patch), var_ = new Set(arena.map(yama));
  const l = [...haberOku(uzakHaber || window.HABERLER).filter(h => h.oyun !== "arena" || !yama(h) || !var_.has(yama(h))), ...arena];
  for (const id of ["pmw", "kart", "drive", "cark", "gg", ...(arena.length ? [] : ["arena"])]) l.push(...commitOku(id, commitler[id]));
  return l.sort((a, b) => b.t - a.t);
};

/* ---- kapalı kutu ---- */
const kutu = document.createElement("iframe");
kutu.hidden = true; kutu.setAttribute("sandbox", "allow-scripts"); kutu.src = "kutu.html";
let kutuHazir; const kutuAcildi = new Promise(r => kutuHazir = r), soranlar = {};
addEventListener("message", e => {
  if (e.source !== kutu.contentWindow) return;
  if (e.data.id === "acildi") kutuHazir(); else soranlar[e.data.id]?.(e.data.v);
});
document.body.append(kutu);
let no = 0;
const coz = async (metin, al) => {
  if (!metin) return null;
  await kutuAcildi;
  return new Promise(r => { const id = ++no; soranlar[id] = v => { delete soranlar[id]; r(v); }; setTimeout(() => soranlar[id]?.(null), 3000); kutu.contentWindow.postMessage({ id, metin, al }, "*"); });
};

/* ---- parçalar ---- */
const kunye = n => `<div class="kaynak">${esc(n.kaynak)} ${zaman(n.t)}</div>`;
const notYaz = (n, ad) => `<article class="not">${ad ? kunye(n) : `<div class="kaynak">${zaman(n.t)}</div>`}<h3>${esc(n.baslik)}</h3>${n.ozet ? `<p>${esc(n.ozet)}</p>` : ""}
  ${n.madde.length ? `<ul class="oz">${n.madde.map(m => `<li${m.tur ? ` class="${m.tur}" title="${TUR[m.tur]}"` : ""}>${m.kim ? `<b>${esc(m.kim)}:</b> ` : ""}${esc(m.y)}</li>`).join("")}</ul>` : ""}
  ${n.link && !n.oyun ? `<button class="bag" data-link="${esc(n.link)}">${esc(n.yazi || "Aç")}</button>` : ""}</article>`;

const kisaDurum = o => {
  if (!o) return ["", ""];
  if (o.is === "indiriyor") return [o.toplam ? `%${Math.floor(o.indi / o.toplam * 100)} indi` : "İndiriliyor", "dikkat"];
  if (o.is === "kuruyor") return ["Kuruluyor", "dikkat"];
  if (o.is === "siliyor") return ["Siliniyor", ""];
  if (o.acik) return ["Oynanıyor", "dikkat"];
  if (o.guncelleme) return ["Güncelleme var", "dikkat"];
  return [o.kurulu ? "Hazır" : "Kurulu değil", ""];
};

/* ---- sol menü ---- */
const menu = () => {
  $("#oyunlar").innerHTML = Object.entries(OYUN).map(([id, o]) => `<button class="oyun-sec" data-git="${id}"><img src="${o.resim}" alt=""><span>${o.ad}<small></small></span></button>`).join("");
};
const menuDurum = () => {
  $$("[data-git]", $(".yan")).forEach(b => {
    b.dataset.git === sayfa ? b.setAttribute("aria-current", "page") : b.removeAttribute("aria-current");
    const o = durum?.oyunlar[b.dataset.git], s = $("small", b);
    if (!s) return;
    const [y, c] = kisaDurum(o);
    s.textContent = y; s.className = c;
    b.classList.toggle("yok", !!o && !o.kurulu);
  });
};

/* ---- ana sayfa ---- */
const ana = () => {
  const l = hepsi(), gorulen = new Set(), sec = [];
  for (const n of l) { const a = n.oyun || n.kaynak; if (!gorulen.has(a)) { gorulen.add(a); sec.push(n); } }
  for (const n of l) if (sec.length < 6 && !sec.includes(n)) sec.push(n);
  const [ilk, ...diger] = sec, git = n => n.oyun ? `data-git="${n.oyun}"` : `data-git="notlar"`;
  return `<section class="afis" aria-hidden="true"><div class="dunya"><img class="gok" src="img/gok.webp" alt="">
    <div class="harfler"><img src="img/p1.webp" alt="" style="left:28.564%;width:11.853%"><img src="img/e.webp" alt="" style="left:40.416%;width:9.343%;animation-delay:.1s"><img src="img/p2.webp" alt="" style="left:50.454%;width:12.12%;animation-delay:.2s"><img src="img/i.webp" alt="" style="left:63.001%;width:5.873%;animation-delay:.3s"></div>
    <img class="dag" src="img/dag.webp" alt=""><img class="on" src="img/bulut.webp" alt=""></div></section>
  <section class="ic karsila">
    <div>${ilk ? `<button class="manset" ${git(ilk)}><div class="res"><img src="${ilk.resim || "img/gok.webp"}" data-yedek="${OYUN[ilk.oyun]?.resim || "img/gok.webp"}" alt=""></div>${kunye(ilk)}<h3>${esc(ilk.baslik)}</h3>${ilk.haber ? `<p>${esc(ilk.ozet)}</p>` : `<ul class="oz">${ilk.madde.slice(0, 3).map(m => `<li>${esc(m.y)}</li>`).join("")}</ul>`}</button>` : ""}</div>
    <div class="sira">${diger.slice(0, 5).map(n => `<button ${git(n)}>${kunye(n)}<span>${esc(n.baslik)}</span></button>`).join("")}<button class="bag" data-git="notlar" style="border:0">Bütün yama notları</button></div>
  </section>`;
};

// Sitedeki haberin resmi client'ın içinde yoksa oyunun kendi resmi görünür.
document.addEventListener("error", e => { const i = e.target, y = i.dataset?.yedek; if (y) { delete i.dataset.yedek; i.src = y; } }, true);

/* ---- oyun sayfası ---- */
const oyunSayfasi = id => {
  const o = OYUN[id], l = hepsi().filter(n => n.oyun === id);
  return `<section class="kapak"><img src="${o.resim}" alt=""><div class="yazi"><h1>${o.ad}</h1><p>${esc(o.giris)}</p></div></section>
  <div class="ic islem" id="islem"></div>
  <div class="ic iki"><section class="kolon"><h2>Yama notları</h2>${l.map(n => notYaz(n)).join("") || `<p class="sis">${bakiyor ? "Notlar yükleniyor." : "Bu oyun için henüz not yok."}</p>`}</section>
  <section class="kolon"><h2>Oyun hakkında</h2><ul class="oz">${o.oz.map(m => `<li>${esc(m)}</li>`).join("")}</ul>
  <h3>Tuşlar</h3><dl>${o.tus.map(([t, a]) => `<dt>${esc(t)}</dt><dd>${esc(a)}</dd>`).join("")}</dl>${o.telif ? `<p class="sis">© 2026 ${esc(o.telif)}</p>` : ""}</section></div>`;
};
const surumYaz = (id, s) => !s ? "" : id === "drive" ? "Sürüm " + s : "Sürüm " + s.slice(0, 7);
let islemKalip = "";
const islem = () => {
  const k = $("#islem"), o = durum?.oyunlar[sayfa]; if (!k || !o) return;
  const kalip = [sayfa, o.is, o.kurulu, o.guncelleme, o.acik, o.boyut, o.surum].join("|");
  if (kalip !== islemKalip || !k.children.length) {
    islemKalip = kalip;
    const odak = k.contains(document.activeElement);
    if (o.is) k.innerHTML = `<div class="ilerleme"><div class="cizgi" role="progressbar" aria-label="${OYUN[sayfa].ad}"><i></i></div><div><span></span>${o.is === "indiriyor" ? `<button class="bag" data-is="iptal">İptal et</button>` : ""}</div></div>`;
    else if (!o.kurulu) k.innerHTML = `<button class="dugme buyuk" data-is="kur">İndir</button><span class="sis">Kurulu değil</span>`;
    else k.innerHTML = `<button class="dugme buyuk" data-is="${o.guncelleme && !o.acik ? "kur" : "oyna"}" ${o.acik && sayfa === "drive" ? "disabled" : ""}>${o.acik ? sayfa === "drive" ? "Oynanıyor" : "Oyuna dön" : o.guncelleme ? "Güncelle" : "Oyna"}</button>
      ${o.guncelleme && !o.acik ? `<button class="bag" data-is="oyna">Güncellemeden oyna</button>` : ""}
      <button class="bag" data-is="klasorAc">Klasörü aç</button>${sayfa === "arena" ? `<button class="bag" data-is="kisayol">Masaüstüne koy</button>` : ""}${o.acik ? "" : `<button class="bag" data-is="sil">Sil</button>`}
      <span class="sis">${[surumYaz(sayfa, o.surum), o.boyut ? mb(o.boyut) : ""].filter(Boolean).join(", ")}</span>`;
    if (odak) $("button:not(:disabled)", k)?.focus();
  }
  if (o.is) {
    const y = o.toplam ? o.indi / o.toplam * 100 : 0, belli = o.is === "indiriyor" && o.toplam > 0;
    $(".cizgi", k).classList.toggle("belirsiz", !belli);
    $("i", k).style.width = belli ? y + "%" : "";
    if (belli) $(".cizgi", k).setAttribute("aria-valuenow", Math.floor(y)); else $(".cizgi", k).removeAttribute("aria-valuenow");
    $(".ilerleme span", k).textContent = o.is === "kuruyor" ? "Kuruluyor" : o.is === "siliyor" ? "Siliniyor" : belli ? `%${Math.floor(y)}, ${mb(o.indi)} / ${mb(o.toplam)}` : o.indi ? `${mb(o.indi)} indi` : "Dosyalara bakılıyor";
  }
};

/* ---- yama notları ve ayarlar ---- */
const notlar = () => {
  const l = hepsi().filter(n => !suzgec || n.oyun === suzgec);
  return `<section class="ic duz"><h1>Yama notları</h1><div class="suz">${[["", "Hepsi"], ...Object.entries(OYUN).map(([i, o]) => [i, o.ad])].map(([i, a]) => `<button data-suz="${i}" aria-pressed="${i === suzgec}">${a}</button>`).join("")}</div>
  ${l.map(n => notYaz(n, true)).join("") || `<p class="sis">Henüz not yok.</p>`}</section>`;
};
const ayarlar = () => {
  const a = durum?.ayar || {};
  const anahtar = (k, b, y) => `<div class="satir"><div><h3>${b}</h3><p>${y}</p></div><button class="anahtar" role="switch" aria-checked="${!!a[k]}" aria-label="${b}" data-ayar="${k}"><i></i></button></div>`;
  return `<section class="ic duz"><h1>Ayarlar</h1>
  <div class="satir"><div><h3>Oyunların klasörü</h3><p class="yol">${esc(a.klasor)}</p><p>PEPI: Drive kendi kurulum yerini kullanır.</p></div><button class="bag" data-komut="klasorSec">Değiştir</button></div>
  ${anahtar("otomatik", "Oyunları kendiliğinden güncelle", "Client açıkken yeni sürüm çıkarsa kurulu oyunlara iner.")}
  ${anahtar("kucult", "Oyun açılınca client küçülsün", "Oyunu kapatınca geri gelir.")}
  <div class="satir"><div><h3>Masaüstü kısayolu</h3><p>Client'ı bilgisayarına yerleştirir ve masaüstüne kısayol koyar.</p></div><button class="bag" data-komut="masaustu">Kısayol koy</button></div>
  <div class="satir"><div><h3>Güncellemeler</h3><p>Her 15 dakikada bir GitHub'a bakılır. Client da kendini günceller, yenisi bir sonraki açılışta gelir.</p></div><button class="bag" data-komut="yenile" id="yenile" ${bakiyor ? "disabled" : ""}>${bakiyor ? "Bakılıyor" : "Şimdi bak"}</button></div><p class="sis" style="margin-top:28px">PEPI Client ${esc(durum?.istemci?.surum || "")} © 2026 yagizdas ve Badi-M</p></section>`;
};

/* ---- arkadaşlar: sayfası arkadaslar.js içinde ---- */
const dost = window.ARKADASLAR({ $, $$, esc, yolla, OYUN, zaman, sor: (...a) => sor(...a), bildir: m => bildir(m), burada: () => sayfa === "arkadaslar", git: s => git(s), ciz: () => ciz(), kurulu: id => !!durum?.oyunlar[id]?.kurulu });

/* ---- çizim ---- */
let sonHtml = "";
const ciz = yeni => {
  const m = $("#sayfa"), html = sayfa === "ana" ? ana() : sayfa === "notlar" ? notlar() : sayfa === "ayarlar" ? ayarlar() : sayfa === "arkadaslar" ? dost.sayfa() : oyunSayfasi(sayfa);
  if (yeni || html !== sonHtml) {
    const y = yeni ? 0 : m.scrollTop, odak = !yeni && m.contains(document.activeElement) ? [document.activeElement.dataset.ayar, document.activeElement.dataset.suz] : null;
    sonHtml = html; m.innerHTML = html; m.scrollTop = y;
    if (odak) (odak[0] != null ? $(`[data-ayar="${odak[0]}"]`) : odak[1] != null ? $(`[data-suz="${odak[1]}"]`) : null)?.focus();
  }
  menuDurum(); islem(); dost.doldur();
};
const git = s => { sayfa = s; ciz(true); };

const bildir = m => { const b = $("#bildirim"); $("p", b).textContent = m; b.hidden = false; clearTimeout(bekleyen); bekleyen = setTimeout(() => b.hidden = true, 9000); };
$("#bildirim button").onclick = () => $("#bildirim").hidden = true;

const sor = (baslik, yazi, evet) => new Promise(r => {
  const d = $("#sor"), b = $$("button", d);
  $("h2", d).textContent = baslik; $("p", d).textContent = yazi; b[0].textContent = evet;
  d.returnValue = "";
  b.forEach(x => x.onclick = () => d.close(x.value));
  d.onclose = () => r(d.returnValue === "evet");
  d.showModal(); b[1].focus();
});

document.addEventListener("click", async e => {
  const b = e.target.closest("button"); if (!b) return;
  const v = b.dataset;
  if (v.git) git(v.git);
  else if (v.dost) dost.tik(v);
  else if (v.k) yolla(v.k);
  else if (v.link) yolla("disari", { deger: v.link });
  else if (v.suz != null) { suzgec = v.suz; ciz(); }
  else if (v.ayar) yolla("ayar", { deger: v.ayar });
  else if (v.komut) { if (v.komut === "yenile") { bakiyor = true; ciz(); } yolla(v.komut); }
  else if (v.is === "sil") {
    const id = sayfa;
    if (await sor(`${OYUN[id].ad} silinsin mi?`, "Oyunun dosyaları bilgisayarından kalkar, oyun içi kayıtların durur. İstediğin zaman tekrar indirebilirsin.", "Oyunu sil")) yolla("sil", { oyun: id });
  }
  else if (v.is) yolla(v.is, { oyun: sayfa });
});
$$("[data-cubuk]").forEach(c => c.addEventListener("mousedown", e => {
  if (e.button || e.target.closest("button")) return;
  e.preventDefault(); yolla(e.detail === 2 ? "buyut" : "surukle");
}));
$("[data-ustten]").addEventListener("mousedown", e => { if (!e.button) { e.preventDefault(); yolla("ustten"); } });

/* ---- client'ın kendi güncellemesi ---- */
const INDIR = "https://github.com/Badi-M/pepi-client/releases/latest/download/PEPI-Client.exe";
const istemciDurum = i => {
  const b = $("#yeni"); if (!i) return;
  b.hidden = !(i.hazir || i.elle);
  if (i.hazir) { b.dataset.komut = "yenidenAc"; delete b.dataset.link; b.innerHTML = `Yeni sürüm hazır: ${esc(i.hazir)}<small>Yeniden başlat</small>`; }
  else if (i.elle) { b.dataset.link = INDIR; b.innerHTML = `Yeni sürüm var: ${esc(i.elle)}<small>Bu klasöre yazılamadı, indir</small>`; }
};

/* ---- client'tan gelenler ---- */
kopru?.addEventListener("message", async ({ data: d }) => {
  if (d.tur === "durum") {
    for (const [id, o] of Object.entries(d.oyunlar)) if (o.kismi) d.oyunlar[id] = { ...durum?.oyunlar[id], ...o };
    const ilk = !durum; durum = d;
    $("#ag").hidden = !d.cevrimdisi;
    istemciDurum(d.istemci);
    if (ilk || sayfa === "ayarlar") ciz(); else { menuDurum(); islem(); dost.davetCiz(); }
  }
  else if (d.tur === "notlar") {
    commitler = d.notlar;
    [patch, uzakHaber] = await Promise.all([coz(d.notlar.patch, "patch"), coz(d.notlar.haber, "haber")]);
    ciz();
  }
  else if (dost.gelen(d)) return;
  else if (d.tur === "git") git(d.sayfa);
  else if (d.tur === "bakti") { bakiyor = false; ciz(); }
  else if (d.tur === "hata" || d.tur === "tamam") bildir(d.mesaj);
});

// Pencere açılırken tarayıcı ilk düğmeyi seçer; kullanıcı dokunana kadar seçimi sayfada tut.
let elle = false;
for (const o of ["keydown", "mousedown"]) addEventListener(o, () => elle = true, { once: true, capture: true });
document.addEventListener("focusin", e => { if (!elle && e.target.matches("button")) $("#sayfa").focus(); });

menu(); ciz(true); yolla("hazir");
})();
