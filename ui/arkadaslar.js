/* Arkadaşlar sayfası: profil, arkadaş listesi, istekler ve sohbet. Bilgiler client'tan gelir (src/Arkadas.cs). */
window.ARKADASLAR = ({ $, $$, esc, yolla, OYUN, zaman, sor, bildir, burada, git, ciz, kurulu }) => {
  let ben = null, liste = [], bagli = false, bilgi = false, secili = null, mesajlar = [], duzenle = false, renk = 0, davetOyunu = null;
  const cagrilan = new Set();   // odası hazırlanırken beklenenler
  const taslak = {};

  const resim = (ad, r) => `<span class="kisi-resim r${+r || 0}" aria-hidden="true">${esc([...(ad || "?")][0].toLocaleUpperCase("tr"))}</span>`;
  const saat = t => new Date(t).toLocaleTimeString("tr-TR", { hour: "2-digit", minute: "2-digit" });
  const once = t => {
    if (!t) return "Çevrimdışı";
    const dk = Math.floor((Date.now() - t) / 6e4);
    return dk < 2 ? "Az önce çıktı" : dk < 60 ? `${dk} dakika önce buradaydı` : dk < 1440 ? `${Math.floor(dk / 60)} saat önce buradaydı` : `${Math.floor(dk / 1440)} gün önce buradaydı`;
  };
  const neYapiyor = d => {
    if (!bagli) return ["Bağlantı yok", ""];
    if (!d.acik) return [once(d.son), ""];
    if (!d.oyun) return ["Çevrimiçi", "burada"];
    if (d.oyun === "gg") return ["PEPI.GG'ye bakıyor", "oynuyor"];
    return [`${OYUN[d.oyun]?.ad || "Bir oyun"} oynuyor`, "oynuyor"];
  };
  const durumYaz = d => { const [y, c] = neYapiyor(d); return `<small class="${c}">${esc(y)}</small>`; };
  const kisi = d => liste.find(x => x.kod === d);
  const davetYaz = d => !davetOyunu || !d.acik || !bagli ? "" : cagrilan.has(d.kod) || d.cagrildi ? `<button class="bag davet-et" disabled>${d.cagrildi ? "Çağrıldı" : "Çağrılıyor"}</button>`
    : `<button class="bag davet-et" data-dost="davet" data-kod="${d.kod}" aria-label="${esc(d.ad)}: ${OYUN[davetOyunu].ad} için davet et">Davet et</button>`;

  /* ---- sayfa: iskelet bir kere çizilir, içini doldur() yeniler. Yoksa yazarken yazı silinirdi. ---- */
  const sayfa = () => {
    if (!bilgi) return "";
    if (!ben || duzenle) return `<section class="ic duz tanis"><h1>${ben ? "Profilin" : "Arkadaşlar"}</h1>
      ${ben ? "" : "<p>Arkadaşlarını ekle, kim ne oynuyor gör, mesaj at. Üyelik yok, profilin bu bilgisayarda durur.</p>"}
      <form data-form="profil"><label for="ad">Adın</label><input id="ad" maxlength="20" autocomplete="off" spellcheck="false" value="${esc(ben?.ad)}" required>
      <fieldset class="renkler"><legend>Rengin</legend>${["Turuncu", "Yeşil", "Pembe", "Mavi", "Sarı", "Mor"].map((a, i) => `<button type="button" class="r${i}" data-dost="renk" data-no="${i}" aria-label="${a}"></button>`).join("")}</fieldset>
      <div class="dugmeler"><button class="dugme">${ben ? "Kaydet" : "Profili oluştur"}</button>${ben ? `<button type="button" class="bag" data-dost="vazgec">Vazgeç</button>` : ""}</div></form></section>`;
    return `<div class="dostluk"><section class="dostlar"><h1>Arkadaşlar</h1>
      <div class="kisi benim">${resim(ben.ad, ben.renk)}<div><b>${esc(ben.ad)}</b><button class="bag" data-dost="duzenle">Düzenle</button></div></div>
      <div class="kodum"><span>Arkadaş kodun</span><code>${esc(ben.kod)}</code><button class="bag" data-dost="kopyala">Kopyala</button></div>
      <form class="ekle" data-form="ekle"><label for="kod">Arkadaş ekle</label><input id="kod" placeholder="Arkadaşının kodu" maxlength="40" autocomplete="off" spellcheck="false" required><button class="dugme">İstek yolla</button></form>
      <div id="dostlar"></div></section>
      <section class="sohbet" id="sohbet" aria-label="Sohbet"></section></div>`;
  };

  const degistir = (k, html) => {
    if (k.dataset.son === html) return false;
    const o = k.contains(document.activeElement) ? document.activeElement.dataset : null;
    k.dataset.son = html; k.innerHTML = html;
    if (o) $$("button", k).find(b => b.dataset.dost === o.dost && b.dataset.kod === o.kod)?.focus();
    return true;
  };

  const listeCiz = () => {
    const k = $("#dostlar"); if (!k) return;
    const istek = liste.filter(d => d.durum === "gelen"), giden = liste.filter(d => d.durum === "giden");
    const dostlar = liste.filter(d => d.durum === "dost").sort((a, b) => b.acik - a.acik || (b.sonMesaj || 0) - (a.sonMesaj || 0) || a.ad.localeCompare(b.ad, "tr"));
    degistir(k, (istek.length ? `<h2>Seni ekleyenler</h2>${istek.map(d => `<div class="kisi">${resim(d.ad, d.renk)}<div><b>${esc(d.ad)}</b><span class="iki-is"><button class="bag" data-dost="kabul" data-kod="${d.kod}">Kabul et</button><button class="bag" data-dost="reddet" data-kod="${d.kod}">Sil</button></span></div></div>`).join("")}` : "")
      + (dostlar.length ? `<h2>Arkadaşların</h2>${dostlar.map(d => `<div class="kisi-sira"><button class="kisi${d.acik && bagli ? "" : " kapali"}" data-dost="ac" data-kod="${d.kod}"${d.kod === secili ? ' aria-current="true"' : ""}>${resim(d.ad, d.renk)}<div><b>${esc(d.ad)}</b>${durumYaz(d)}</div>${d.okunmamis ? `<span class="sayi">${d.okunmamis > 99 ? "99+" : d.okunmamis}</span>` : ""}</button>${davetYaz(d)}</div>`).join("")}` : "")
      + (giden.length ? `<h2>Cevap beklenenler</h2>${giden.map(d => `<div class="kisi kapali">${resim("?", 0)}<div><b>${d.kodYazi}</b><small>Client'ını açınca isteğini görür</small><span class="iki-is"><button class="bag" data-dost="geriAl" data-kod="${d.kod}">İsteği geri al</button></span></div></div>`).join("")}` : ""));
  };

  const sohbetCiz = () => {
    const k = $("#sohbet"); if (!k) return;
    const d = kisi(secili);
    if (!d) {
      k.dataset.kod = "";
      k.innerHTML = liste.some(x => x.durum === "dost") ? `<div class="bos"><h2>Kiminle konuşacaksın?</h2><p>Soldan bir arkadaşını seç.</p></div>`
        : `<div class="bos"><h2>Henüz arkadaşın yok</h2><p>Kodunu kopyalayıp arkadaşına yolla ya da onun kodunu soldaki kutuya yaz.</p></div>`;
      return;
    }
    if (k.dataset.kod !== secili) {
      k.dataset.kod = secili;
      k.innerHTML = `<header></header><div class="mesajlar" tabindex="0" role="log" aria-label="Mesajlar"></div><form data-form="mesaj"><input id="yazi" aria-label="Mesaj" placeholder="Mesaj yaz" maxlength="500" autocomplete="off"><button class="dugme">Yolla</button></form>`;
      $("#yazi").value = taslak[secili] || "";
    }
    degistir($("header", k), `<div class="kisi${d.acik && bagli ? "" : " kapali"}">${resim(d.ad, d.renk)}<div><b>${esc(d.ad)}</b>${durumYaz(d)}</div></div>${davetYaz(d)}<button class="bag" data-dost="cikar" data-kod="${d.kod}">Arkadaşlıktan çıkar</button>`);
    const m = $(".mesajlar", k), dipte = !m.dataset.son || m.scrollHeight - m.scrollTop - m.clientHeight < 60;
    let gun = "";
    const html = mesajlar.map(x => {
      const g = new Date(x.t).toDateString(), bas = g !== gun ? `<div class="gun">${zaman(new Date(x.t))}</div>` : ""; gun = g;
      return `${bas}<div class="mesaj${x.ben ? " ben" : ""}${x.ben && !x.gitti ? " bekler" : ""}">${esc(x.yazi)}<small>${x.ben && !x.gitti ? (d.acik && bagli ? "gidiyor" : "bekliyor") + ", " : ""}${saat(x.t)}</small></div>`;
    }).join("") || `<div class="bos"><p>Henüz mesaj yok. ${esc(d.ad)} kapalıyken yazarsan mesajın bekler, ikiniz de açıkken gider.</p></div>`;
    if (degistir(m, html) && dipte) m.scrollTop = m.scrollHeight;
  };

  const okundu = () => { if (burada() && document.hasFocus() && kisi(secili)?.okunmamis) yolla("okundu", { deger: secili }); };
  addEventListener("focus", okundu);

  // Gelen davetler hangi sayfada olunursa olunsun görünür.
  const davetCiz = () => {
    const l = liste.filter(d => d.davet && OYUN[d.davet]), k = $("#davetler");
    k.hidden = !l.length;
    degistir(k, l.map(d => `<div class="davet"><img src="${OYUN[d.davet].resim}" alt=""><div><p><b>${esc(d.ad)}</b> seni ${OYUN[d.davet].ad} oynamaya çağırıyor.</p><span class="iki-is"><button class="dugme" data-dost="katil" data-kod="${d.kod}">${kurulu(d.davet) ? "Katıl" : "İndir ve katıl"}</button><button class="bag" data-dost="davetSil" data-kod="${d.kod}">Şimdi olmaz</button></span></div></div>`).join(""));
  };

  const doldur = () => {
    davetCiz();
    const n = liste.reduce((t, d) => t + (d.durum === "gelen" ? 1 : d.okunmamis || 0), 0), s = $("#sayi");
    s.hidden = !n; s.textContent = n > 99 ? "99+" : n; s.setAttribute("aria-label", `${n} yeni`);
    if (!burada()) return;
    $$("[data-dost=renk]").forEach(b => b.setAttribute("aria-pressed", +b.dataset.no === renk));
    listeCiz(); sohbetCiz(); okundu();
  };

  const ac = k => { secili = k; mesajlar = []; yolla("sohbet", { deger: k }); if (!burada()) git("arkadaslar"); else doldur(); $("#yazi")?.focus(); };

  const tik = async v => {
    const d = kisi(v.kod);
    if (v.dost === "renk") { renk = +v.no; doldur(); }
    else if (v.dost === "duzenle") { duzenle = true; renk = ben.renk; ciz(); $("#ad").focus(); }
    else if (v.dost === "vazgec") { duzenle = false; ciz(); }
    else if (v.dost === "kopyala") yolla("kodKopyala");
    else if (v.dost === "ac") ac(v.kod);
    else if (v.dost === "kabul") yolla("arkadasKabul", { deger: v.kod });
    else if (v.dost === "reddet" || v.dost === "geriAl") yolla("arkadasSil", { deger: v.kod });
    else if (v.dost === "davet") { cagrilan.add(v.kod); doldur(); yolla("davet", { deger: v.kod }); }
    else if (v.dost === "katil" || v.dost === "davetSil") yolla(v.dost, { deger: v.kod });
    else if (v.dost === "cikar" && d && await sor(`${d.ad} çıkarılsın mı?`, "Aranızdaki mesajlar bu bilgisayardan silinir. Tekrar konuşmak için yeniden eklemen gerekir.", "Arkadaşlıktan çıkar")) yolla("arkadasSil", { deger: v.kod });
  };

  document.addEventListener("submit", e => {
    const f = e.target.dataset.form; if (!f) return;
    e.preventDefault();
    if (f === "profil") { const ad = $("#ad").value.trim(); if (ad) { duzenle = false; yolla("profil", { deger: ad, renk }); } }
    else if (f === "ekle") yolla("arkadasEkle", { deger: $("#kod").value });
    else if (f === "mesaj") {
      const y = $("#yazi"), yazi = y.value.trim(); if (!yazi) return;
      yolla("mesaj", { kod: secili, deger: yazi });
      y.value = ""; delete taslak[secili];
      const m = $("#sohbet .mesajlar"); m.scrollTop = m.scrollHeight;
    }
  });
  document.addEventListener("input", e => { if (e.target.id === "yazi") taslak[secili] = e.target.value; });
  // Kapalı arkadaşın "kaç dakika önce" yazısı ilerlesin.
  setInterval(() => { if (burada()) doldur(); }, 60000);

  /* ---- client'tan gelenler; bu sayfayla ilgiliyse true ---- */
  const gelen = d => {
    if (d.tur === "dostlar") {
      ({ ben, liste, bagli, davetOyunu } = d); bilgi = true;
      if (secili && kisi(secili)?.durum !== "dost") { secili = null; mesajlar = []; }
      if (burada()) ciz(); else doldur();
    }
    else if (d.tur === "sohbet") { if (d.kod === secili) { mesajlar = d.mesajlar; doldur(); } }
    else if (d.tur === "eklendi") { const k = $("#kod"); if (k) k.value = ""; bildir(d.mesaj); }
    else if (d.tur === "mesaj") { if (!burada() || secili !== d.kod) bildir(`${d.ad}: ${d.yazi.length > 90 ? d.yazi.slice(0, 90) + "…" : d.yazi}`); }
    else if (d.tur === "istek") bildir(`${d.ad} seni arkadaş olarak ekledi.`);
    else if (d.tur === "davetBitti") { cagrilan.delete(d.kod); doldur(); }
    else if (d.tur === "davetSor") sor("Yarıştan çıkılsın mı?", "Arkadaşını çağırmak için oda kurulacak. Şu anki yarışın yarıda kalır.", "Oda kur ve çağır").then(e => { if (e && kisi(d.kod)) { cagrilan.add(d.kod); doldur(); yolla("davet", { deger: d.kod, zorla: true }); } });
    else return false;
    return true;
  };

  return { sayfa, doldur, davetCiz, tik, gelen };
};
