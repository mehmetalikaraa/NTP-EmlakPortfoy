'use strict';
/* Emlak Paneli (PWA). Framework yok. Kullanıcı verisi asla innerHTML'e yazılmaz: yalnızca h() ile textContent kullanılır. */
(function () {
  const TOKEN_ANAHTARI = 'emlak_token', AD_ANAHTARI = 'emlak_ad', BITIS_ANAHTARI = 'emlak_bitis', ID_ANAHTARI = 'emlak_id', OKUNAN_ANAHTARI = 'emlak_okunan_bildirim';
  const TUR = { satilik: 'Satılık', kiralik: 'Kiralık' };
  const TIP = { daire: 'Daire', villa: 'Villa', arsa: 'Arsa', isyeri: 'İşyeri' };
  const DURUM = { aktif: 'Aktif', satildi: 'Satıldı', kiralandi: 'Kiralandı', pasif: 'Pasif' };
  const GTUR = { arama: 'Arama', ziyaret: 'Ziyaret', mesaj: 'Mesaj', not: 'Not' };
  const RDURUM = { bekliyor: 'Bekliyor', onaylandi: 'Onaylandı', reddedildi: 'Reddedildi', iptal: 'İptal' };

  const icerik = document.getElementById('icerik');
  const ust = document.getElementById('ust');
  const alt = document.getElementById('alt');
  const baslikEl = document.getElementById('baslik');

  // ---------- yardımcılar ----------
  /** Güvenli eleman üretici: string çocuklar textContent olarak eklenir. */
  function h(etiket, ozellikler, ...cocuklar) {
    const e = document.createElement(etiket);
    for (const [k, v] of Object.entries(ozellikler || {})) {
      if (v === null || v === undefined || v === false) continue;
      if (k === 'class') e.className = v;
      else if (k.startsWith('on') && typeof v === 'function') e.addEventListener(k.slice(2), v);
      else if (k === 'value') e.value = v;
      else if (k === 'checked' || k === 'disabled' || k === 'hidden' || k === 'multiple' || k === 'required') e[k] = !!v;
      else e.setAttribute(k, v === true ? '' : String(v));
    }
    for (const c of cocuklar.flat()) {
      if (c === null || c === undefined || c === false) continue;
      e.appendChild(typeof c === 'object' ? c : document.createTextNode(String(c)));
    }
    return e;
  }
  const para = (n) => (n === null || n === undefined) ? '-' : new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 0 }).format(n);
  const tarihSaat = (s) => new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' });
  const saat = (s) => new Date(s).toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
  const sayiOrNull = (v) => { v = String(v ?? '').trim().replace(',', '.'); if (v === '') return null; const n = Number(v); return Number.isFinite(n) ? n : null; };
  const metinOrNull = (v) => { v = String(v ?? '').trim(); return v === '' ? null : v; };
  const telGuvenli = (t) => String(t || '').replace(/[^0-9+]/g, '');
  const fotoUrl = (u) => (typeof u === 'string' && u.startsWith('/foto/')) ? u : '';
  const ilanLinki = (kod) => location.origin + '/i/' + encodeURIComponent(kod);

  /** wa.me adresi (sunucudaki TelefonNumarasi.Uluslararasi ile aynı kurallar); numara geçersizse null. */
  function whatsappLinki(telefon, mesaj) {
    const t = String(telefon || '').trim();
    let r = t.replace(/[^0-9]/g, ''), yurtDisi = t.startsWith('+');
    if (!yurtDisi && r.startsWith('00')) { r = r.slice(2); yurtDisi = true; }
    let no = null;
    if (/^900\d{10}$/.test(r)) no = '90' + r.slice(3);
    else if (/^90\d{10}$/.test(r)) no = r;
    else if (yurtDisi) no = /^(?!90)\d{8,15}$/.test(r) ? r : null;
    else if (/^0[1-9]\d{9}$/.test(r)) no = '90' + r.slice(1);
    else if (/^[1-9]\d{9}$/.test(r)) no = '90' + r;
    return no && 'https://wa.me/' + no + '?text=' + encodeURIComponent(mesaj);
  }
  function whatsappDugmesi(telefon, mesaj) {
    const link = whatsappLinki(telefon, mesaj);
    return link ? h('a', { class: 'dugme ikincil', href: link, target: '_blank', rel: 'noopener' }, 'WhatsApp') : null;
  }
  const ilanMesaji = (i) => [i.baslik, [TUR[i.tur], i.odaSayisi, i.m2 ? i.m2 + ' m²' : null, i.ilce + ' / ' + i.il].filter(Boolean).join(' · '), para(i.fiyat), ilanLinki(i.herkeseAcikKod)].join('\n');
  function randevuMesaji(r) {
    const d = new Date(r.baslangic), tz = { timeZone: 'Europe/Istanbul' };
    const zaman = d.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', weekday: 'long', ...tz }) + ' saat ' + d.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit', ...tz });
    const cumle = r.durum === 'onaylandi' ? zaman + ' randevunuz onaylandı.'
      : r.durum === 'bekliyor' ? zaman + ' için randevu talebinizi aldık, kısa sürede dönüş yapacağız.'
        : zaman + ' randevusu maalesef gerçekleşemeyecek. Size uygun başka bir gün belirleyelim mi?';
    return 'Merhaba ' + r.talepEdenAd + ',\n' + cumle + '\nİlan: ' + (r.ilanBaslik || '');
  }

  let toastZaman;
  function bildir(mesaj) {
    const t = document.getElementById('toast');
    t.textContent = mesaj; t.classList.add('goster');
    clearTimeout(toastZaman); toastZaman = setTimeout(() => t.classList.remove('goster'), 2600);
  }

  // ---------- API ----------
  class ApiHatasi extends Error { constructor(m, d) { super(m); this.durum = d; } }
  function oturumAcik() {
    const bitis = localStorage.getItem(BITIS_ANAHTARI);
    if (bitis && new Date(bitis) < new Date()) { oturumuKapat(); return false; }
    return !!localStorage.getItem(TOKEN_ANAHTARI);
  }
  function oturumuKapat() {
    [TOKEN_ANAHTARI, AD_ANAHTARI, BITIS_ANAHTARI, ID_ANAHTARI, OKUNAN_ANAHTARI].forEach((k) => localStorage.removeItem(k));
  }
  let gezinti = 0; // her sayfa geçişinde artar
  async function istek(yol, { method = 'GET', govde, form, blob } = {}) {
    // Terk edilen sayfanın geç gelen okuması hiç sonuçlanmaz; böylece yeni açılan sayfanın üstüne yazamaz.
    const sira = gezinti, eskidi = () => method === 'GET' && sira !== gezinti, bekletme = () => new Promise(() => {});
    const basliklar = {};
    const token = localStorage.getItem(TOKEN_ANAHTARI);
    if (token) basliklar.Authorization = 'Bearer ' + token;
    let body;
    if (form) body = form;
    else if (govde !== undefined) { basliklar['Content-Type'] = 'application/json'; body = JSON.stringify(govde); }
    let yanit;
    try { yanit = await fetch('/api' + yol, { method, headers: basliklar, body, cache: 'no-store' }); }
    catch { if (eskidi()) return bekletme(); throw new ApiHatasi('Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.', 0); }
    if (yanit.status === 401 && yol !== '/auth/login') {
      oturumuKapat(); location.hash = '#/giris';
      throw new ApiHatasi('Oturum süresi doldu, tekrar giriş yapın.', 401);
    }
    if (eskidi()) return bekletme();
    if (!yanit.ok) {
      let mesaj = 'İşlem başarısız (' + yanit.status + ').';
      try {
        const j = await yanit.json();
        if (j.errors) mesaj = Object.values(j.errors).flat().join(' ');
        else if (j.detail || j.title) mesaj = j.detail || j.title;
      } catch { /* gövde yok */ }
      throw new ApiHatasi(mesaj, yanit.status);
    }
    if (blob) return { blob: await yanit.blob(), ad: (/filename="?([^";]+)"?/.exec(yanit.headers.get('Content-Disposition') || '') || [])[1] };
    if (yanit.status === 204) return null;
    const sonuc = await yanit.json();
    return eskidi() ? bekletme() : sonuc;
  }

  // ---------- genel bileşenler ----------
  function hataKutusu(e) { return h('div', { class: 'hata', role: 'alert' }, e.message || String(e)); }
  function yukleniyor() { return h('div', { class: 'bos' }, 'Yükleniyor…'); }
  function ekranaKoy(...cocuklar) { icerik.replaceChildren(...cocuklar.flat().filter(Boolean)); }
  async function korumali(fn) {
    ekranaKoy(yukleniyor());
    try { await fn(); } catch (e) { if (e.durum !== 401) ekranaKoy(hataKutusu(e)); }
  }
  function alan(etiket, girdi) { return h('div', null, h('label', null, etiket), girdi); }
  function secenekler(harita, secili, bosEtiket) {
    return [bosEtiket !== undefined ? h('option', { value: '' }, bosEtiket) : null,
      ...Object.entries(harita).map(([k, v]) => h('option', { value: k, selected: k === secili }, v))];
  }
  /** Fotoğrafa dokununca tam ekran açar; yanlara kaydırılır, dışarı dokununca kapanır. */
  function fotoBuyut(urller, baslangic) {
    const liste = urller.filter(Boolean);
    if (!liste.length) return;
    // Geçmişe bir adım eklenir ki telefonun geri tuşu sayfayı değil fotoğrafı kapatsın.
    let kapaniyor = false;
    const kapat = () => { if (!kapaniyor) { kapaniyor = true; history.back(); } };
    const tus = (e) => { if (e.key === 'Escape') kapat(); };
    history.pushState({ foto: true }, '');
    document.addEventListener('keydown', tus);
    window.addEventListener('popstate', () => { kap.remove(); document.removeEventListener('keydown', tus); }, { once: true });
    const kap = h('div', { class: 'fotoperde', onclick: kapat },
      h('div', { class: 'fotoserit' }, liste.map((u) => h('img', { src: u, alt: '' }))),
      h('button', { type: 'button', class: 'fotokapat', 'aria-label': 'Kapat' }, '×'));
    document.body.appendChild(kap);
    kap.querySelector('.fotoserit').scrollLeft = kap.clientWidth * (baslangic || 0);
  }
  function ilanKarti(ilan, ekstra) {
    const ilkFoto = fotoUrl(ilan.fotograflar?.[0]?.url);
    return h('div', { class: 'kart' },
      h('a', { class: 'ilan', href: '#/ilan/' + ilan.id, style: 'text-decoration:none;color:inherit' },
        ilkFoto ? h('img', { src: ilkFoto, alt: '', loading: 'lazy', onerror: (ev) => ev.target.replaceWith(h('div', { class: 'resimsiz' })) }) : h('div', { class: 'resimsiz' }),
        h('div', { class: 'metin' },
          h('h3', null, ilan.baslik),
          h('div', { class: 'fiyat' }, para(ilan.fiyat)),
          h('div', { class: 'soluk' }, [ilan.ilce, ilan.il].filter(Boolean).join(', ')),
          ilan.durum !== 'aktif' ? h('span', { class: 'rozet ' + ilan.durum }, DURUM[ilan.durum] || ilan.durum) : null,
          ekstra || null)));
  }
  async function paylas(baslik, url) {
    if (navigator.share) {
      try { await navigator.share({ title: baslik, url }); return; } catch (e) { if (e.name === 'AbortError') return; }
    }
    await kopyala(url);
  }
  async function kopyala(metin) {
    try { await navigator.clipboard.writeText(metin); bildir('Bağlantı kopyalandı'); }
    catch {
      const t = h('textarea', { style: 'position:fixed;opacity:0' }); t.value = metin; document.body.appendChild(t); t.select();
      try { document.execCommand('copy'); bildir('Bağlantı kopyalandı'); } catch { bildir('Kopyalanamadı: ' + metin); }
      t.remove();
    }
  }

  /** Tarihi geçtiği hâlde yanıtlanmamış talep: artık onaylanamaz, bekleyen sayılmaz. */
  const suresiGecti = (r) => r.durum === 'bekliyor' && new Date(r.bitis) <= new Date();
  /** İlan kapanırken (satıldı/kiralandı) açık randevusu varsa sorar; sunucu bu randevuları iptal eder. */
  async function kapatmaOnayi(ilanId, yeniDurum) {
    if (!ilanId || (yeniDurum !== 'satildi' && yeniDurum !== 'kiralandi')) return true;
    const acik = (await istek('/randevular')).filter((r) => r.ilanId === ilanId && (r.durum === 'bekliyor' || r.durum === 'onaylandi') && new Date(r.bitis) > new Date()).length;
    return acik === 0 || confirm('Bu ilanın ' + acik + ' açık randevusu var; ilan ' + DURUM[yeniDurum].toLocaleLowerCase('tr-TR') + ' olunca iptal edilecek. Devam edilsin mi?');
  }

  // ---------- giriş ----------
  function girisEkrani() {
    ust.hidden = true; alt.hidden = true;
    const hataYeri = h('div');
    const kullanici = h('input', { type: 'text', autocomplete: 'username', required: true, id: 'kullanici' });
    const sifre = h('input', { type: 'password', autocomplete: 'current-password', required: true, id: 'sifre' });
    const dugme = h('button', { type: 'submit' }, 'Giriş yap');
    const form = h('form', { class: 'kart', onsubmit: async (ev) => {
      ev.preventDefault(); hataYeri.replaceChildren(); dugme.disabled = true;
      try {
        const t = await istek('/auth/login', { method: 'POST', govde: { kullaniciAdi: kullanici.value.trim(), sifre: sifre.value } });
        localStorage.setItem(TOKEN_ANAHTARI, t.token); localStorage.setItem(AD_ANAHTARI, t.adSoyad || '');
        localStorage.setItem(BITIS_ANAHTARI, t.bitisUtc); localStorage.setItem(ID_ANAHTARI, String(t.emlakciId || ''));
        location.hash = '#/panel';
      } catch (e) { hataYeri.replaceChildren(hataKutusu(e)); } finally { dugme.disabled = false; }
    } },
      alan('Kullanıcı adı', kullanici), alan('Şifre', sifre), hataYeri, h('div', { class: 'dugme-sirasi' }, dugme));
    ekranaKoy(h('div', { class: 'giris' }, h('h1', null, 'Emlak Paneli'), form));
  }

  // ---------- panel ----------
  async function panelEkrani() {
    const p = await istek('/panel');
    const ad = (localStorage.getItem(AD_ANAHTARI) || '').trim().split(/\s+/)[0];
    const sayi = (n, e, renk, href, onclick) => h('a', { class: 'sayi ' + renk, href, onclick }, h('b', null, String(n)), h('span', null, e));
    // Kartlar ilgili listeye, doğru sekme/filtre seçili olarak götürür.
    const randevulara = (sekme) => () => { randevuSekme = sekme; };
    const enCok = Math.max(1, ...p.ilanBasinaIlgi.map((i) => i.goruntulenme));
    ekranaKoy(
      h('div', { class: 'karsila' }, h('small', null, new Date().toLocaleDateString('tr-TR', { weekday: 'long', day: 'numeric', month: 'long' })), h('h2', null, ad ? 'Merhaba, ' + ad + ' 👋' : 'Merhaba 👋')),
      h('div', { class: 'sayi-izgara' },
        sayi(p.bekleyenRandevuSayisi, 'Bekleyen randevu', 'tur-a', '#/randevular', randevulara('bekliyor')),
        sayi(p.aktifIlanSayisi, 'Aktif ilan', 'tur-b', '#/ilanlar', () => Object.assign(filtre, { q: '', durum: 'aktif', tur: '', tip: '', sayfa: 1 })),
        sayi(p.musteriSayisi, 'Müşteri', 'tur-c', '#/musteriler')),
      h('div', { class: 'baslik2' }, 'Bugünkü randevular'),
      p.bugunkuRandevular.length === 0 ? h('div', { class: 'kart bos' }, 'Bugün randevu yok.') :
        p.bugunkuRandevular.map((r) => h('a', { class: 'kart randevu', href: '#/randevular', onclick: randevulara(r.durum === 'onaylandi' || r.durum === 'bekliyor' ? r.durum : '') },
          h('div', { class: 'saat' }, saat(r.baslangic)),
          h('div', { class: 'metin' },
            h('strong', null, r.ilanBaslik || ('İlan #' + r.ilanId)),
            h('div', { class: 'soluk' }, r.talepEdenAd + ' · ' + r.talepEdenTelefon)),
          h('span', { class: 'rozet ' + r.durum }, RDURUM[r.durum]))),
      kazancBolumu(),
      h('details', { class: 'ayrinti' },
        h('summary', null, 'İlgi ayrıntıları'),
        h('div', { class: 'baslik2' }, 'En çok ilgi gören ilanlar'),
        p.enCokIlgiGoren.length === 0 ? h('div', { class: 'kart bos' }, 'Henüz veri yok.') :
          p.enCokIlgiGoren.map((i, n) => h('a', { class: 'kart sira', href: '#/ilan/' + i.ilanId },
            h('span', { class: 'no' }, String(n + 1)),
            h('span', { class: 'metin' }, h('strong', null, i.baslik), h('span', { class: 'soluk' }, i.goruntulenme + ' görüntülenme · ' + i.favori + ' favori')))),
        h('div', { class: 'baslik2' }, 'İlan başına ilgi'),
        p.ilanBasinaIlgi.length === 0 ? h('div', { class: 'kart bos' }, 'İlan yok.') :
          h('div', { class: 'kart' }, p.ilanBasinaIlgi.map((i) => h('div', { class: 'ilgi' },
            h('div', { class: 'satir' },
              h('span', { class: 'ad' }, i.baslik),
              h('span', { class: 'soluk', style: 'white-space:nowrap' }, i.goruntulenme + ' 👁 · ' + i.favori + ' ♥')),
            h('div', { class: 'cubuk' }, h('i', { style: 'width:' + Math.round(i.goruntulenme / enCok * 100) + '%' })))))));
  }

  // ---------- ilanlar ----------
  const filtre = { q: '', durum: '', tur: '', tip: '', sayfa: 1 };
  async function ilanlarEkrani() {
    const arama = h('input', { type: 'search', placeholder: 'Başlıkta ara…', value: filtre.q, id: 'ilan-ara' });
    const durum = h('select', null, secenekler(DURUM, filtre.durum, 'Tüm durumlar'));
    const tur = h('select', null, secenekler(TUR, filtre.tur, 'Satılık/Kiralık'));
    const tip = h('select', null, secenekler(TIP, filtre.tip, 'Tüm tipler'));
    const liste = h('div');
    const sayfalama = h('div', { class: 'dugme-sirasi' });
    async function yukle() {
      filtre.q = arama.value.trim(); filtre.durum = durum.value; filtre.tur = tur.value; filtre.tip = tip.value;
      // Bu sayfa İlanlarım'dır: yalnızca oturum açan emlakçının ilanları (düzenlenip silinebilenler).
      const qs = new URLSearchParams({ sayfa: filtre.sayfa, sayfaBoyutu: 20, benim: 'true' });
      for (const k of ['q', 'durum', 'tur', 'tip']) if (filtre[k]) qs.set(k, filtre[k]);
      liste.replaceChildren(yukleniyor());
      try {
        const s = await istek('/ilanlar?' + qs);
        liste.replaceChildren(...(s.ogeler.length ? s.ogeler.map((i) => ilanKarti(i)) : [h('div', { class: 'bos' }, 'İlan bulunamadı.')]));
        const sonSayfa = Math.max(1, Math.ceil(s.toplam / s.sayfaBoyutu));
        sayfalama.replaceChildren(
          h('button', { class: 'ikincil', disabled: filtre.sayfa <= 1, onclick: () => { filtre.sayfa--; yukle(); } }, '‹ Önceki'),
          h('span', { class: 'soluk', style: 'align-self:center;text-align:center' }, filtre.sayfa + ' / ' + sonSayfa + ' (' + s.toplam + ' ilan)'),
          h('button', { class: 'ikincil', disabled: filtre.sayfa >= sonSayfa, onclick: () => { filtre.sayfa++; yukle(); } }, 'Sonraki ›'));
      } catch (e) { if (e.durum !== 401) liste.replaceChildren(hataKutusu(e)); }
    }
    let zamanlayici;
    arama.addEventListener('input', () => { clearTimeout(zamanlayici); zamanlayici = setTimeout(() => { filtre.sayfa = 1; yukle(); }, 350); });
    for (const s of [durum, tur, tip]) s.addEventListener('change', () => { filtre.sayfa = 1; yukle(); });
    ekranaKoy(h('div', { class: 'araclar' }, arama), h('div', { class: 'filtre' }, durum, tur), h('div', { class: 'filtre' }, tip),
      liste, sayfalama, h('a', { class: 'dugme fab', href: '#/ilan-yeni' }, '+ Yeni ilan'));
    await yukle();
  }

  /** Fiyat geçmişi yalnızca bölüm ilk açıldığında istenir. */
  function fiyatGecmisiBolumu(id) {
    const yer = h('div', { style: 'margin-top:8px' });
    let istendi = false;
    return h('details', { class: 'kart ayrinti', ontoggle: async (ev) => {
      if (!ev.target.open || istendi) return;
      istendi = true; yer.replaceChildren(h('div', { class: 'soluk' }, 'Yükleniyor…'));
      try {
        const g = await istek('/ilanlar/' + id + '/fiyat-gecmisi');
        yer.replaceChildren(...(g.length ? g.map((f) => h('div', { class: 'satir', style: 'padding:3px 0' },
          h('span', { class: 'soluk' }, new Date(f.tarih).toLocaleDateString('tr-TR')),
          h('span', null, h('del', { class: 'soluk' }, para(f.eskiFiyat)), ' ' + para(f.yeniFiyat)))) : [h('div', { class: 'soluk' }, 'Fiyat hiç değişmedi.')]));
      } catch (e) { istendi = false; yer.replaceChildren(h('div', { class: 'soluk' }, e.message)); }
    } }, h('summary', null, 'Fiyat geçmişi'), yer);
  }

  async function ilanDetayEkrani(id) {
    const ilan = await istek('/ilanlar/' + id);
    const link = ilanLinki(ilan.herkeseAcikKod);
    // Başka emlakçının ilanı yalnızca görüntülenir; sahibinin adı ve telefonu gösterilir.
    const benim = String(ilan.emlakciId) === localStorage.getItem(ID_ANAHTARI);
    // Satıldı/Kiralandı seçilince önce kapatma formu açılır (alıcı, son fiyat, komisyon).
    const kapatYeri = h('div');
    const kapanis = ilan.tur === 'satilik' ? 'satildi' : 'kiralandi';
    const durum = h('select', { onchange: async (ev) => {
      if (ev.target.value === kapanis && ilan.durum !== kapanis) { kapatYeri.replaceChildren(satisKapatFormu(ilan, kapanis, () => { kapatYeri.replaceChildren(); durum.value = ilan.durum; })); return; }
      kapatYeri.replaceChildren();
      try {
        if (!await kapatmaOnayi(id, ev.target.value)) { ev.target.value = ilan.durum; return; }
        ilan.durum = (await istek('/ilanlar/' + id + '/durum', { method: 'PATCH', govde: { durum: ev.target.value } })).durum; bildir('Durum güncellendi'); bildirimleriYukle();
      }
      catch (e) { bildir(e.message); ev.target.value = ilan.durum; }
    } }, secenekler(DURUM, ilan.durum));
    // Durumu başka yerden kapatılmış ilanın satış bilgisi sonradan da girilebilsin.
    if (benim && ilan.durum === kapanis) istek('/satislar').then((s) => {
      if (s.some((x) => x.ilanId === ilan.id)) return;
      const ac = h('button', { type: 'button', class: 'ikincil', onclick: () => kapatYeri.replaceChildren(satisKapatFormu(ilan, kapanis, () => kapatYeri.replaceChildren(ac))) },
        ilan.tur === 'satilik' ? 'Satış bilgilerini gir' : 'Kiralama bilgilerini gir');
      if (!kapatYeri.hasChildNodes()) kapatYeri.replaceChildren(ac);
    }).catch(() => {});
    const eslesenYeri = h('div', null, h('div', { class: 'soluk' }, 'Yükleniyor…'));
    istek('/ilanlar/' + id + '/eslesen-musteriler').then((m) => {
      eslesenYeri.replaceChildren(...(m.length ? m.map((x) => h('a', { class: 'satir', href: '#/musteri/' + x.musteri.id, style: 'padding:6px 0;text-decoration:none;color:inherit' },
        h('span', null, x.musteri.adSoyad), h('span', { class: 'rozet uyum' }, '%' + x.uyum))) : [h('div', { class: 'soluk' }, 'Uyan müşteri yok.')]));
    }).catch((e) => eslesenYeri.replaceChildren(h('div', { class: 'soluk' }, e.message)));
    const detaylar = [['Tür', TUR[ilan.tur]], ['Tip', TIP[ilan.tip]], ['Oda', ilan.odaSayisi], ['m²', ilan.m2], ['Bina yaşı', ilan.binaYasi], ['Kat', ilan.kat],
      ['Konum', [ilan.mahalle, ilan.ilce, ilan.il].filter(Boolean).join(', ')]].filter(([, v]) => v !== null && v !== undefined && v !== '');
    ekranaKoy(
      ilan.fotograflar.length ? h('div', { class: 'fotolar' }, ilan.fotograflar.map((f, n) => h('div', { class: 'foto' }, h('img', { src: fotoUrl(f.url), alt: '', onclick: () => fotoBuyut(ilan.fotograflar.map((x) => fotoUrl(x.url)), n) })))) : null,
      h('div', { class: 'kart' },
        h('h2', null, ilan.baslik), h('div', { class: 'fiyat' }, para(ilan.fiyat)),
        h('div', { class: 'soluk' }, [ilan.mahalle, ilan.ilce, ilan.il].filter(Boolean).join(', ')),
        ilan.aciklama ? h('p', { style: 'white-space:pre-wrap' }, ilan.aciklama) : null,
        benim ? h('div', null, alan('Durum', durum), kapatYeri) : h('div', { class: 'satir', style: 'padding:3px 0' }, h('span', { class: 'soluk' }, 'Emlakçı'),
          h('span', null, ilan.emlakciAdi || '-', ilan.emlakciTelefon ? h('a', { href: 'tel:' + ilan.emlakciTelefon.replace(/[^\d+]/g, ''), style: 'margin-left:6px' }, ilan.emlakciTelefon) : null))),
      h('details', { class: 'kart ayrinti' }, h('summary', null, 'Ayrıntılar'),
        h('div', { style: 'margin-top:8px' }, detaylar.map(([k, v]) => h('div', { class: 'satir', style: 'padding:3px 0' }, h('span', { class: 'soluk' }, k), h('span', null, String(v))))),
        h('div', { class: 'soluk', style: 'margin-top:6px' }, ilan.goruntulenmeSayisi + ' görüntülenme')),
      benim && fiyatGecmisiBolumu(id),
      h('details', { class: 'kart ayrinti' }, h('summary', null, 'Herkese açık bağlantı'), h('div', { class: 'soluk', style: 'word-break:break-all;margin-top:8px' }, link),
        h('div', { class: 'dugme-sirasi' },
          h('button', { onclick: () => paylas(ilan.baslik, link) }, 'Paylaş'),
          // Numarasız wa.me: kişi WhatsApp'ın içinden seçilir.
          h('a', { class: 'dugme ikincil', href: 'https://wa.me/?text=' + encodeURIComponent(ilanMesaji(ilan)), target: '_blank', rel: 'noopener' }, 'WhatsApp'),
          h('button', { class: 'ikincil', onclick: () => kopyala(link) }, 'Kopyala'),
          h('a', { class: 'dugme ikincil', href: link, target: '_blank', rel: 'noopener' }, 'Aç'))),
      h('details', { class: 'kart ayrinti' }, h('summary', null, 'Uyan müşteriler'), h('div', { style: 'margin-top:8px' }, eslesenYeri)),
      benim && h('div', { class: 'dugme-sirasi' },
        h('a', { class: 'dugme', href: '#/ilan-duzenle/' + id }, 'Düzenle'),
        h('button', { class: 'tehlike', onclick: async () => {
          if (!confirm('Bu ilan ve fotoğrafları silinsin mi?')) return;
          try {
            try { await istek('/ilanlar/' + id, { method: 'DELETE' }); }
            catch (e) { // 409: ilanın randevu kayıtları var, ayrıca onay ister
              if (e.durum !== 409) throw e;
              if (!confirm(e.message + ' Yine de silinsin mi?')) return;
              await istek('/ilanlar/' + id + '?onay=true', { method: 'DELETE' });
            }
            bildir('İlan silindi'); location.hash = '#/ilanlar';
          } catch (e) { bildir(e.message); }
        } }, 'Sil')));
  }

  /** Satış/kiralama kapatma: ilan sayfasında, durum seçiminin altında açılır. */
  function satisKapatFormu(ilan, kapanis, vazgec) {
    const satis = ilan.tur === 'satilik', kisi = satis ? 'Alıcı' : 'Kiracı';
    const oner = (f) => satis ? Math.round(f * 0.02) : f; // sunucudaki KomisyonHesabi ile aynı
    const yerelBugun = () => { const d = new Date(); return new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10); };
    const yenile = () => { if (location.hash === '#/ilan/' + ilan.id) korumali(() => ilanDetayEkrani(ilan.id)); };
    let musteriler = [], komisyonElle = false;
    const musteri = h('select', { name: 'musteri' }, h('option', { value: '' }, 'Kayıtlı müşteri değil'));
    istek('/musteriler').then((m) => { musteriler = m; musteri.append(...m.map((x) => h('option', { value: x.id }, x.adSoyad))); }).catch(() => {});
    const ad = h('input', { name: 'aliciAd', required: true, maxlength: 150 });
    const telefon = h('input', { name: 'aliciTelefon', type: 'tel', maxlength: 30 });
    const fiyat = h('input', { name: 'sonFiyat', type: 'number', inputmode: 'decimal', min: '1', step: 'any', required: true, value: ilan.fiyat });
    const komisyon = h('input', { name: 'komisyon', type: 'number', inputmode: 'decimal', min: '0', step: 'any', required: true, value: oner(ilan.fiyat) });
    const tarih = h('input', { name: 'tarih', type: 'date', required: true, max: yerelBugun(), value: yerelBugun() });
    const not = h('input', { name: 'not', maxlength: 2000 });
    musteri.addEventListener('change', () => { const m = musteriler.find((x) => String(x.id) === musteri.value); if (m) { ad.value = m.adSoyad; telefon.value = m.telefon || ''; } });
    komisyon.addEventListener('input', () => { komisyonElle = true; });
    fiyat.addEventListener('input', () => { if (!komisyonElle) komisyon.value = oner(sayiOrNull(fiyat.value) ?? 0); });
    const hataYeri = h('div');
    const kaydet = h('button', { type: 'submit' }, satis ? 'Satışı kaydet' : 'Kiralamayı kaydet');
    const yalniz = h('button', { type: 'button', class: 'ikincil' }, 'Yalnızca durumu değiştir');
    const dugmeler = (kapali) => { kaydet.disabled = yalniz.disabled = kapali; };
    async function calistir(is, mesaj) {
      hataYeri.replaceChildren(); dugmeler(true);
      try {
        if (ilan.durum !== kapanis && !await kapatmaOnayi(ilan.id, kapanis)) { dugmeler(false); return; }
        await is(); bildir(mesaj); bildirimleriYukle(); yenile();
      } catch (e) { hataYeri.replaceChildren(hataKutusu(e)); dugmeler(false); }
    }
    yalniz.addEventListener('click', () => calistir(() => istek('/ilanlar/' + ilan.id + '/durum', { method: 'PATCH', govde: { durum: kapanis } }), 'Durum güncellendi'));
    return h('form', { class: 'satis-kapat', onsubmit: (ev) => {
      ev.preventDefault();
      calistir(() => istek('/satislar', { method: 'POST', govde: { ilanId: ilan.id, musteriId: musteri.value ? +musteri.value : null, aliciAd: ad.value.trim(),
        aliciTelefon: metinOrNull(telefon.value), sonFiyat: sayiOrNull(fiyat.value) ?? 0, komisyon: sayiOrNull(komisyon.value) ?? 0, tarih: tarih.value, not: metinOrNull(not.value) } }),
      satis ? 'Satış kaydedildi' : 'Kiralama kaydedildi');
    } },
      alan('Müşteri', musteri), alan(kisi + ' adı', ad),
      h('div', { class: 'iki' }, alan(satis ? 'Son fiyat (₺)' : 'Aylık kira (₺)', fiyat), alan('Komisyon (₺)', komisyon)),
      alan('Tarih', tarih),
      h('details', { class: 'ayrinti' }, h('summary', null, 'Telefon ve not'), alan('Telefon', telefon), alan('Not', not)),
      hataYeri, h('div', { class: 'dugme-sirasi' }, kaydet, yalniz, h('button', { type: 'button', class: 'ikincil', onclick: vazgec }, 'Vazgeç')));
  }

  /** Panelde kapalı gelen "Kazanç" bölümü; veri ilk açılışta istenir. */
  function kazancBolumu() {
    const yer = h('div', null, yukleniyor());
    let istendi = false;
    return h('details', { class: 'ayrinti', ontoggle: async (ev) => {
      if (!ev.target.open || istendi) return;
      istendi = true;
      try {
        const k = await istek('/kazanc?ay=6');
        const enCok = Math.max(1, ...k.aylar.map((a) => a.komisyon));
        yer.replaceChildren(h('div', { class: 'kart' },
          h('div', { class: 'satir' }, h('span', { class: 'soluk' }, 'Bu ay komisyon'), h('span', { class: 'fiyat' }, para(k.buAyKomisyon))),
          h('div', { class: 'satir' }, h('span', { class: 'soluk' }, 'Son 6 ay'), h('span', null, para(k.toplamKomisyon) + ' · ' + k.satisSayisi + ' satış, ' + k.kiralamaSayisi + ' kiralama')),
          [...k.aylar].reverse().map((a) => h('div', { class: 'ilgi' },
            h('div', { class: 'satir' }, h('span', { class: 'ad' }, new Date(a.ay + 'T00:00:00').toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' })), h('span', { class: 'soluk' }, para(a.komisyon))),
            h('div', { class: 'cubuk' }, h('i', { style: 'width:' + Math.round(a.komisyon / enCok * 100) + '%' }))))));
      } catch (e) { istendi = false; yer.replaceChildren(hataKutusu(e)); }
    } }, h('summary', null, 'Kazanç'), yer);
  }

  /** Telefon fotoğraflarını yüklemeden önce küçültür (sunucu sınırı 5 MB). */
  async function kucult(dosya) {
    if (dosya.size <= 1.5 * 1024 * 1024 && /^image\/(jpeg|png|webp)$/.test(dosya.type)) return dosya;
    try {
      const bmp = await createImageBitmap(dosya);
      const oran = Math.min(1, 1800 / Math.max(bmp.width, bmp.height));
      const c = document.createElement('canvas'); c.width = Math.round(bmp.width * oran); c.height = Math.round(bmp.height * oran);
      c.getContext('2d').drawImage(bmp, 0, 0, c.width, c.height);
      const blob = await new Promise((res) => c.toBlob(res, 'image/jpeg', 0.85));
      return blob || dosya;
    } catch { return dosya; }
  }

  // Leaflet yalnızca harita açılırken (ilan formunda) internetten yüklenir.
  let leafletSozu = null;
  function leafletYukle() {
    if (window.L) return Promise.resolve();
    return leafletSozu || (leafletSozu = new Promise((tamam, hata) => {
      const css = h('link', { rel: 'stylesheet', href: '/lib/leaflet/leaflet.css?v=1.9.4' });
      const js = h('script', { src: '/lib/leaflet/leaflet.js?v=1.9.4' });
      js.onload = () => tamam(); js.onerror = () => { leafletSozu = null; hata(new Error('leaflet')); };
      document.head.append(css, js);
    }));
  }

  async function ilanFormEkrani(id) {
    const i = id ? await istek('/ilanlar/' + id) : { tur: 'satilik', tip: 'daire', durum: 'aktif', fotograflar: [] };
    const f = {
      baslik: h('input', { value: i.baslik || '', required: true, maxlength: 200, name: 'baslik' }),
      aciklama: h('textarea', { name: 'aciklama' }),
      tur: h('select', { name: 'tur' }, secenekler(TUR, i.tur)),
      tip: h('select', { name: 'tip' }, secenekler(TIP, i.tip)),
      fiyat: h('input', { type: 'number', inputmode: 'decimal', min: '0', step: 'any', value: i.fiyat ?? '', required: true, name: 'fiyat' }),
      il: h('input', { value: i.il || '', required: true, name: 'il' }),
      ilce: h('input', { value: i.ilce || '', required: true, name: 'ilce' }),
      mahalle: h('input', { value: i.mahalle || '', name: 'mahalle' }),
      odaSayisi: h('input', { value: i.odaSayisi || '', placeholder: '3+1', name: 'odaSayisi' }),
      m2: h('input', { type: 'number', inputmode: 'numeric', value: i.m2 ?? '', name: 'm2' }),
      binaYasi: h('input', { type: 'number', inputmode: 'numeric', value: i.binaYasi ?? '', name: 'binaYasi' }),
      kat: h('input', { type: 'number', inputmode: 'numeric', value: i.kat ?? '', name: 'kat' }),
      durum: h('select', { name: 'durum' }, secenekler(DURUM, i.durum))
    };
    f.aciklama.value = i.aciklama || '';
    let enlem = i.enlem ?? null, boylam = i.boylam ?? null;
    const konumDurum = h('div', { class: 'soluk' });
    const konumDurumuYaz = (ek) => { konumDurum.textContent = (enlem !== null && boylam !== null
      ? 'Seçilen konum: ' + enlem.toFixed(5) + ', ' + boylam.toFixed(5) : 'Haritada evin yerine dokunun.') + (ek ? ' ' + ek : ''); };
    konumDurumuYaz();
    const haritaKutusu = h('div', { class: 'harita' });
    haritaKutusu.hidden = true;
    const haritaAc = h('button', { type: 'button', class: 'ikincil', onclick: () => haritayiAc() }, 'Haritadan konum seç');
    let leafletHarita = null, igne = null;
    async function adresiDoldur(en, bo) {
      konumDurumuYaz('Adres aranıyor…');
      try {
        const a = await istek('/konum/adres?enlem=' + en + '&boylam=' + bo);
        if (a.il) f.il.value = a.il;
        if (a.ilce) f.ilce.value = a.ilce;
        if (a.mahalle) f.mahalle.value = a.mahalle;
        konumDurumuYaz('İl/ilçe/mahalle dolduruldu' + (a.sokak ? ' (' + a.sokak + ')' : '') + '; gerekirse düzeltin.');
      } catch (e) { konumDurumuYaz(e.durum === 404 ? 'Bu noktanın adresi bulunamadı, elle yazın.' : 'Adres alınamadı, elle yazın.'); }
    }
    function konumKoy(en, bo) {
      enlem = Math.round(en * 1e6) / 1e6; boylam = Math.round(bo * 1e6) / 1e6;
      if (igne) igne.setLatLng([enlem, boylam]); else igne = window.L.marker([enlem, boylam]).addTo(leafletHarita);
      adresiDoldur(enlem, boylam);
    }
    async function haritayiAc() {
      haritaKutusu.hidden = false; haritaAc.disabled = true;
      try { await leafletYukle(); } catch { haritaKutusu.hidden = true; haritaAc.disabled = false; bildir('Harita yüklenemedi, internet bağlantısını kontrol edin.'); return; }
      const L = window.L;
      leafletHarita = L.map(haritaKutusu);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap katkıcıları' }).addTo(leafletHarita);
      if (enlem !== null && boylam !== null) { leafletHarita.setView([enlem, boylam], 16); igne = L.marker([enlem, boylam]).addTo(leafletHarita); }
      else leafletHarita.setView([39.0, 35.2], 6);
      leafletHarita.on('click', (ev) => konumKoy(ev.latlng.lat, ev.latlng.lng));
      setTimeout(() => leafletHarita.invalidateSize(), 0);
    }
    const kuyruk = []; // yüklenecek yeni dosyalar
    const onizleme = new Map(); // dosya -> geçici adres; ekrandan çıkınca bırakılır
    const onizlemeAdresi = (d) => { if (!onizleme.has(d)) onizleme.set(d, URL.createObjectURL(d)); return onizleme.get(d); };
    const onizlemeyiBirak = (d) => { URL.revokeObjectURL(onizleme.get(d)); onizleme.delete(d); };
    window.addEventListener('hashchange', () => [...onizleme.keys()].forEach(onizlemeyiBirak), { once: true });
    const mevcut = h('div', { class: 'fotolar foto-secim' });
    const bekleyen = h('div', { class: 'soluk' });
    function fotolariCiz() {
      mevcut.replaceChildren(...i.fotograflar.map((ft) => h('div', { class: 'foto' }, h('img', { src: fotoUrl(ft.url), alt: '' }),
        h('button', { type: 'button', 'aria-label': 'Fotoğrafı sil', onclick: async () => {
          if (!confirm('Fotoğraf silinsin mi?')) return;
          try { await istek('/ilanlar/' + id + '/fotograf/' + ft.id, { method: 'DELETE' }); i.fotograflar = i.fotograflar.filter((x) => x.id !== ft.id); fotolariCiz(); }
          catch (e) { bildir(e.message); }
        } }, h('span', null, '×')))), ...kuyruk.map((d) => h('div', { class: 'foto' },
        h('img', { src: onizlemeAdresi(d), alt: 'Yeni fotoğraf', onerror: (ev) => ev.target.replaceWith(h('div', { class: 'resimsiz' }, 'Önizleme yok')) }),
        h('button', { type: 'button', 'aria-label': 'Yeni fotoğrafı çıkar', onclick: () => {
          if (kaydet.disabled) return; // yükleme sürerken kuyruk değişmesin
          kuyruk.splice(kuyruk.indexOf(d), 1); onizlemeyiBirak(d); fotolariCiz();
        } }, h('span', null, '×')))));
      bekleyen.textContent = kuyruk.length ? kuyruk.length + ' yeni fotoğraf kaydedilince yüklenecek.' : '';
    }
    const dosyaSec = (capture) => h('input', { type: 'file', accept: 'image/*', multiple: !capture, capture: capture ? 'environment' : null, hidden: true,
      onchange: (ev) => { kuyruk.push(...ev.target.files); ev.target.value = ''; fotolariCiz(); } });
    const kamera = dosyaSec(true), galeri = dosyaSec(false);
    fotolariCiz();

    const hataYeri = h('div');
    const kaydet = h('button', { type: 'submit' }, id ? 'Kaydet' : 'İlanı ekle');
    const form = h('form', { onsubmit: async (ev) => {
      ev.preventDefault(); hataYeri.replaceChildren(); kaydet.disabled = true;
      const govde = {
        baslik: f.baslik.value.trim(), aciklama: metinOrNull(f.aciklama.value), tur: f.tur.value, tip: f.tip.value, fiyat: sayiOrNull(f.fiyat.value) ?? 0,
        il: f.il.value.trim(), ilce: f.ilce.value.trim(), mahalle: metinOrNull(f.mahalle.value), odaSayisi: metinOrNull(f.odaSayisi.value),
        m2: sayiOrNull(f.m2.value), binaYasi: sayiOrNull(f.binaYasi.value), kat: sayiOrNull(f.kat.value), durum: f.durum.value,
        evSahibiId: i.evSahibiId ?? null, enlem, boylam,
        bilinenGuncelleme: i.guncellemeTarihi ?? null // başka yerden değiştirildiyse sunucu reddeder
      };
      try {
        if (govde.durum !== i.durum && !await kapatmaOnayi(id, govde.durum)) { kaydet.disabled = false; return; }
        const kayit = id ? await istek('/ilanlar/' + id, { method: 'PUT', govde }) : await istek('/ilanlar', { method: 'POST', govde });
        let basarisiz = 0;
        for (const d of kuyruk) {
          try {
            const fd = new FormData(); const kucuk = await kucult(d);
            fd.append('dosya', kucuk, d.name || 'foto.jpg');
            await istek('/ilanlar/' + kayit.id + '/fotograf', { method: 'POST', form: fd });
          } catch (e) { basarisiz++; }
        }
        bildir(basarisiz ? 'İlan kaydedildi, ' + basarisiz + ' fotoğraf yüklenemedi' : 'İlan kaydedildi');
        location.hash = '#/ilan/' + kayit.id;
      } catch (e) { hataYeri.replaceChildren(hataKutusu(e)); kaydet.disabled = false; }
    } },
      h('div', { class: 'satir foto-baslik' }, h('span', { class: 'soluk' }, 'Fotoğraflar'),
        h('div', { class: 'satir' },
          h('button', { type: 'button', class: 'ikincil', onclick: () => kamera.click() }, 'Kamera'),
          h('button', { type: 'button', class: 'ikincil', onclick: () => galeri.click() }, 'Galeri'), kamera, galeri)),
      mevcut, bekleyen,
      alan('Başlık', f.baslik),
      h('div', { class: 'iki' }, alan('Tür', f.tur), alan('Tip', f.tip)),
      alan('Fiyat (₺)', f.fiyat),
      h('label', null, 'Konum'), haritaAc, haritaKutusu, konumDurum,
      h('div', { class: 'iki' }, alan('İl', f.il), alan('İlçe', f.ilce)),
      h('div', { class: 'iki' }, alan('Oda sayısı', f.odaSayisi), alan('m²', f.m2)),
      h('details', { class: 'ayrinti' }, h('summary', null, 'Diğer bilgiler'),
        alan('Açıklama', f.aciklama),
        alan('Mahalle', f.mahalle),
        h('div', { class: 'iki' }, alan('Bina yaşı', f.binaYasi), alan('Kat', f.kat)),
        alan('Durum', f.durum)),
      hataYeri,
      h('div', { class: 'dugme-sirasi' }, kaydet, h('a', { class: 'dugme ikincil', href: id ? '#/ilan/' + id : '#/ilanlar' }, 'Vazgeç')));
    ekranaKoy(h('div', { class: 'kart' }, form));
  }

  // ---------- müşteriler ----------
  async function musterilerEkrani() {
    const arama = h('input', { type: 'search', placeholder: 'Müşteri ara…', id: 'musteri-ara' });
    const liste = h('div');
    async function yukle() {
      try {
        const m = await istek('/musteriler' + (arama.value.trim() ? '?q=' + encodeURIComponent(arama.value.trim()) : ''));
        liste.replaceChildren(...(m.length ? m.map((x) => h('a', { class: 'kart satir', href: '#/musteri/' + x.id, style: 'text-decoration:none;color:inherit' },
          h('div', null, h('strong', null, x.adSoyad), h('div', { class: 'soluk' }, [x.telefon, x.arananTur ? TUR[x.arananTur] : null, x.arananIlce].filter(Boolean).join(' · '))),
          h('span', { class: 'soluk' }, '›'))) : [h('div', { class: 'bos' }, 'Müşteri bulunamadı.')]));
      } catch (e) { if (e.durum !== 401) liste.replaceChildren(hataKutusu(e)); }
    }
    let z; arama.addEventListener('input', () => { clearTimeout(z); z = setTimeout(yukle, 350); });
    ekranaKoy(arama, h('div', { style: 'height:8px' }), liste, h('a', { class: 'dugme fab', href: '#/musteri-yeni' }, '+ Yeni müşteri'));
    await yukle();
  }

  async function musteriDetayEkrani(id) {
    const m = await istek('/musteriler/' + id);
    const eslesen = await istek('/musteriler/' + id + '/eslesen-ilanlar');
    const secili = new Set();
    const hataYeri = h('div');
    const pdfDugme = h('button', { disabled: true }, 'Portföy PDF’i oluştur');
    const guncelle = () => { pdfDugme.disabled = secili.size === 0; pdfDugme.textContent = secili.size ? 'Portföy PDF’i oluştur (' + secili.size + ')' : 'Portföy PDF’i oluştur'; };
    pdfDugme.addEventListener('click', async () => {
      hataYeri.replaceChildren(); pdfDugme.disabled = true;
      try {
        const { blob, ad } = await istek('/portfoyler', { method: 'POST', govde: { musteriId: id, ilanIdleri: [...secili] }, blob: true });
        const dosyaAdi = ad || 'portfoy.pdf';
        const dosya = new File([blob], dosyaAdi, { type: 'application/pdf' });
        const url = URL.createObjectURL(blob);
        const sonuc = h('div', { class: 'kart' }, h('strong', null, 'Portföy hazır'),
          h('div', { class: 'dugme-sirasi' },
            h('a', { class: 'dugme', href: url, download: dosyaAdi }, 'İndir'),
            h('a', { class: 'dugme ikincil', href: url, target: '_blank', rel: 'noopener' }, 'Görüntüle'),
            (navigator.canShare && navigator.canShare({ files: [dosya] })) ?
              h('button', { class: 'ikincil', onclick: () => navigator.share({ files: [dosya], title: dosyaAdi }).catch(() => {}) }, 'Paylaş') : null));
        hataYeri.replaceChildren(sonuc);
        bildir('Portföy oluşturuldu');
      } catch (e) { hataYeri.replaceChildren(hataKutusu(e)); }
      guncelle();
    });
    const bilgi = [['Telefon', m.telefon], ['E-posta', m.email], ['Aranan', [m.arananTur ? TUR[m.arananTur] : null, m.arananTip ? TIP[m.arananTip] : null, m.arananIl, m.arananIlce].filter(Boolean).join(' / ')],
      ['Bütçe', (m.minFiyat != null || m.maxFiyat != null) ? para(m.minFiyat) + ' – ' + para(m.maxFiyat) : null],
      ['Oda', (m.minOda != null || m.maxOda != null) ? (m.minOda ?? '?') + ' – ' + (m.maxOda ?? '?') : null],
      ['m²', (m.minM2 != null || m.maxM2 != null) ? (m.minM2 ?? '?') + ' – ' + (m.maxM2 ?? '?') : null], ['Not', m.not]].filter(([, v]) => v);
    ekranaKoy(
      h('div', { class: 'kart' }, h('h2', null, m.adSoyad),
        bilgi.map(([k, v]) => h('div', { class: 'satir', style: 'padding:3px 0' }, h('span', { class: 'soluk' }, k), h('span', { style: 'text-align:right' }, v))),
        h('div', { class: 'dugme-sirasi' },
          m.telefon ? h('a', { class: 'dugme ikincil', href: 'tel:' + telGuvenli(m.telefon) }, 'Ara') : null,
          whatsappDugmesi(m.telefon, 'Merhaba ' + m.adSoyad + ', '),
          h('a', { class: 'dugme', href: '#/musteri-duzenle/' + id }, 'Düzenle'),
          h('button', { class: 'tehlike', onclick: async () => {
            if (!confirm('Müşteri silinsin mi?')) return;
            try { await istek('/musteriler/' + id, { method: 'DELETE' }); bildir('Müşteri silindi'); location.hash = '#/musteriler'; } catch (e) { bildir(e.message); }
          } }, 'Sil'))),
      gorusmelerBolumu(id),
      h('div', { class: 'baslik2' }, 'Eşleşen ilanlar'),
      eslesen.length === 0 ? h('div', { class: 'kart bos' }, 'Uygun ilan bulunamadı.') :
        eslesen.map((x) => h('div', { class: 'kart secim' },
          h('input', { type: 'checkbox', 'aria-label': x.ilan.baslik + ' seç', onchange: (ev) => { ev.target.checked ? secili.add(x.ilan.id) : secili.delete(x.ilan.id); guncelle(); } }),
          h('div', { style: 'flex:1;min-width:0' },
            h('a', { href: '#/ilan/' + x.ilan.id, style: 'color:inherit;text-decoration:none' }, h('strong', null, x.ilan.baslik)),
            h('div', { class: 'fiyat' }, para(x.ilan.fiyat)),
            h('div', { class: 'soluk' }, [x.ilan.ilce, x.ilan.odaSayisi, x.ilan.m2 ? x.ilan.m2 + ' m²' : null].filter(Boolean).join(' · ')),
            h('div', { class: 'satir' }, h('span', { class: 'rozet uyum' }, 'Uyum %' + x.uyum)),
            h('div', { class: 'cubuk' }, h('i', { style: 'width:' + Math.max(0, Math.min(100, Number(x.uyum) || 0)) + '%' }))))),
      hataYeri, eslesen.length ? h('div', { class: 'dugme-sirasi' }, pdfDugme) : null);
  }

  // ---------- görüşmeler ----------
  const gunMetni = (g) => String(g).split('-').reverse().join('.'); // yyyy-MM-dd -> dd.MM.yyyy
  /** Yerel gün (yyyy-MM-dd); sunucu gibi Türkiye saatine göre. */
  const bugunMetni = () => new Date(Date.now() + 3 * 3600 * 1000).toISOString().slice(0, 10);
  /** Müşteri detayındaki açılır bölüm: hızlı ekleme formu ve yeniden eskiye geçmiş. */
  function gorusmelerBolumu(musteriId) {
    const ozet = h('span', null, 'Görüşmeler');
    const liste = h('div', { class: 'soluk' }, 'Yükleniyor…');
    const hataYeri = h('div');
    const tur = h('select', { name: 'gorusmeTuru' }, secenekler(GTUR, 'arama'));
    const not = h('textarea', { name: 'gorusmeNotu', maxlength: 2000, placeholder: 'Ne konuşuldu?' });
    const sonraki = h('input', { type: 'date', name: 'sonrakiArama', min: bugunMetni() });
    const ekle = h('button', { type: 'submit' }, 'Görüşmeyi ekle');
    async function yukle() {
      try {
        const g = await istek('/musteriler/' + musteriId + '/gorusmeler');
        ozet.textContent = g.length ? 'Görüşmeler (' + g.length + ')' : 'Görüşmeler';
        liste.className = g.length ? '' : 'soluk';
        liste.replaceChildren(...(g.length ? g.map(satir) : ['Henüz görüşme yok.']));
      } catch (e) { if (e.durum !== 401) liste.replaceChildren(hataKutusu(e)); }
    }
    async function islem(yol, method, mesaj) {
      try { await istek(yol, { method }); bildir(mesaj); } catch (e) { bildir(e.message); }
      await yukle(); bildirimleriYukle();
    }
    function satir(g) {
      const acik = g.sonrakiArama && !g.hatirlatmaTamam;
      return h('div', { class: 'gorusme' },
        h('div', { class: 'satir' }, h('span', null, h('strong', null, GTUR[g.tur] || g.tur), h('span', { class: 'soluk' }, ' · ' + tarihSaat(g.tarih))),
          h('button', { type: 'button', class: 'ikincil kucuk', 'aria-label': 'Görüşmeyi sil', onclick: () => {
            if (confirm('Görüşme silinsin mi?')) islem('/gorusmeler/' + g.id, 'DELETE', 'Görüşme silindi');
          } }, '×')),
        g.not ? h('div', { style: 'white-space:pre-wrap;overflow-wrap:anywhere' }, g.not) : null,
        acik ? h('div', { class: 'satir' }, h('span', { class: 'rozet bekliyor' }, 'Aranacak: ' + gunMetni(g.sonrakiArama)),
          h('button', { type: 'button', class: 'ikincil kucuk', onclick: () => islem('/gorusmeler/' + g.id + '/tamamla', 'PATCH', 'Arama tamamlandı') }, 'Arandı')) : null);
    }
    const form = h('form', { onsubmit: async (ev) => {
      ev.preventDefault(); hataYeri.replaceChildren(); ekle.disabled = true;
      try {
        await istek('/musteriler/' + musteriId + '/gorusmeler', { method: 'POST',
          govde: { tur: tur.value, not: metinOrNull(not.value), sonrakiArama: metinOrNull(sonraki.value) } });
        not.value = ''; sonraki.value = ''; bildir('Görüşme eklendi');
        await yukle(); bildirimleriYukle();
      } catch (e) { hataYeri.replaceChildren(hataKutusu(e)); } finally { ekle.disabled = false; }
    } }, h('div', { class: 'iki' }, alan('Tür', tur), alan('Sonraki arama', sonraki)), alan('Not', not), hataYeri, h('div', { class: 'dugme-sirasi' }, ekle));
    yukle();
    return h('details', { class: 'kart ayrinti' }, h('summary', null, ozet), form, h('div', { style: 'margin-top:12px' }, liste));
  }

  async function musteriFormEkrani(id) {
    const m = id ? await istek('/musteriler/' + id) : {};
    const g = (ad, v, ozel) => h('input', Object.assign({ value: v ?? '', name: ad }, ozel));
    const f = {
      adSoyad: g('adSoyad', m.adSoyad, { required: true, maxlength: 150 }), telefon: g('telefon', m.telefon, { type: 'tel' }), email: g('email', m.email, { type: 'email' }),
      not: h('textarea', { name: 'not' }), arananTur: h('select', { name: 'arananTur' }, secenekler(TUR, m.arananTur || '', 'Farketmez')),
      arananTip: h('select', { name: 'arananTip' }, secenekler(TIP, m.arananTip || '', 'Farketmez')),
      minFiyat: g('minFiyat', m.minFiyat, { type: 'number', inputmode: 'decimal', step: 'any' }), maxFiyat: g('maxFiyat', m.maxFiyat, { type: 'number', inputmode: 'decimal', step: 'any' }),
      arananIl: g('arananIl', m.arananIl), arananIlce: g('arananIlce', m.arananIlce),
      minOda: g('minOda', m.minOda, { type: 'number', inputmode: 'numeric' }), maxOda: g('maxOda', m.maxOda, { type: 'number', inputmode: 'numeric' }),
      minM2: g('minM2', m.minM2, { type: 'number', inputmode: 'numeric' }), maxM2: g('maxM2', m.maxM2, { type: 'number', inputmode: 'numeric' })
    };
    f.not.value = m.not || '';
    const digerDolu = [m.email, m.not, m.minFiyat, m.arananIl, m.minOda, m.maxOda, m.minM2, m.maxM2].some((v) => v !== null && v !== undefined && v !== '');
    const diger = h('details', { class: 'ayrinti', open: digerDolu }, h('summary', null, 'Diğer bilgiler'),
      alan('İl', f.arananIl), alan('En az fiyat (₺)', f.minFiyat),
      h('div', { class: 'iki' }, alan('En az oda', f.minOda), alan('En çok oda', f.maxOda)),
      h('div', { class: 'iki' }, alan('En az m²', f.minM2), alan('En çok m²', f.maxM2)),
      alan('E-posta', f.email), alan('Not', f.not));
    const hataYeri = h('div'); const kaydet = h('button', { type: 'submit' }, 'Kaydet');
    const form = h('form', { onsubmit: async (ev) => {
      ev.preventDefault(); hataYeri.replaceChildren(); kaydet.disabled = true;
      const govde = { adSoyad: f.adSoyad.value.trim(), telefon: metinOrNull(f.telefon.value), email: metinOrNull(f.email.value), not: metinOrNull(f.not.value),
        arananTur: metinOrNull(f.arananTur.value), arananTip: metinOrNull(f.arananTip.value), minFiyat: sayiOrNull(f.minFiyat.value), maxFiyat: sayiOrNull(f.maxFiyat.value),
        arananIl: metinOrNull(f.arananIl.value), arananIlce: metinOrNull(f.arananIlce.value), minOda: sayiOrNull(f.minOda.value), maxOda: sayiOrNull(f.maxOda.value),
        minM2: sayiOrNull(f.minM2.value), maxM2: sayiOrNull(f.maxM2.value) };
      try {
        const k = id ? await istek('/musteriler/' + id, { method: 'PUT', govde }) : await istek('/musteriler', { method: 'POST', govde });
        bildir('Müşteri kaydedildi'); location.hash = '#/musteri/' + k.id;
      } catch (e) {
        hataYeri.replaceChildren(hataKutusu(e)); kaydet.disabled = false;
        // Sunucunun geri çevirdiği değer kapalı bölümde olabilir.
        if (e.durum === 400 && [...diger.querySelectorAll('input,textarea')].some((x) => x.value)) { diger.open = true; hataYeri.scrollIntoView({ block: 'center' }); }
      }
    } },
      alan('Ad soyad', f.adSoyad), alan('Telefon', f.telefon),
      h('div', { class: 'iki' }, alan('Aranan tür', f.arananTur), alan('Aranan tip', f.arananTip)),
      h('div', { class: 'iki' }, alan('En çok fiyat (₺)', f.maxFiyat), alan('İlçe', f.arananIlce)),
      diger,
      hataYeri, h('div', { class: 'dugme-sirasi' }, kaydet, h('a', { class: 'dugme ikincil', href: id ? '#/musteri/' + id : '#/musteriler' }, 'Vazgeç')));
    // Kapalı bölümdeki geçersiz alan görünsün: tarayıcı uyarısı gizli alanda çıkamaz.
    form.addEventListener('invalid', (ev) => { const b = ev.target.closest('details'); if (b) b.open = true; }, true);
    ekranaKoy(h('div', { class: 'kart' }, form));
  }

  // ---------- randevular ----------
  let randevuSekme = 'bekliyor';
  async function randevularEkrani() {
    const liste = h('div');
    const sekmeler = h('div', { class: 'sekmeler' });
    async function yukle() {
      sekmeler.replaceChildren(...[['bekliyor', 'Bekleyen'], ['onaylandi', 'Onaylı'], ['', 'Tümü']].map(([k, e]) =>
        h('button', { type: 'button', class: randevuSekme === k ? 'aktif' : '', onclick: () => { randevuSekme = k; yukle(); } }, e)));
      liste.replaceChildren(yukleniyor());
      try {
        const r = await istek('/randevular' + (randevuSekme ? '?durum=' + randevuSekme : ''));
        const bugun = new Date(); bugun.setHours(0, 0, 0, 0);
        const gorunen = randevuSekme === 'onaylandi' ? r.filter((x) => new Date(x.bitis) >= bugun) : randevuSekme === 'bekliyor' ? r.filter((x) => !suresiGecti(x)) : r;
        liste.replaceChildren(...(gorunen.length ? gorunen.map((x) => {
          const karar = async (islem) => {
            try { await istek('/randevular/' + x.id + '/' + islem, { method: 'PATCH' }); bildir(islem === 'onayla' ? 'Randevu onaylandı' : 'Randevu reddedildi'); yukle(); bildirimleriYukle(); }
            catch (e) { bildir(e.message); yukle(); }
          };
          const eylemler = h('div');
          const eylemDugmesi = (metin, sinif, onclick) => h('button', { type: 'button', class: sinif, onclick }, metin);
          const gonder = (islem) => () => { eylemler.querySelectorAll('button').forEach((b) => { b.disabled = true; }); karar(islem); };
          const eylemleriCiz = () => eylemler.replaceChildren(h('div', { class: 'dugme-sirasi' },
            eylemDugmesi('Onayla', null, gonder('onayla')), eylemDugmesi('Reddet', 'sessiz', reddiSor)));
          // Reddetme tek dokunuşla olmaz: aynı kartta onay istenir.
          function reddiSor() {
            const vazgec = eylemDugmesi('Vazgeç', 'ikincil', () => { eylemleriCiz(); eylemler.querySelector('.sessiz').focus(); });
            eylemler.replaceChildren(h('div', { class: 'ret-onayi', role: 'group', 'aria-label': 'Reddedilsin mi?' },
              h('strong', null, 'Reddedilsin mi?'),
              h('div', { class: 'dugme-sirasi' }, eylemDugmesi('Evet, reddet', 'tehlike', gonder('reddet')), vazgec)));
            vazgec.focus();
          }
          if (x.durum === 'bekliyor') eylemleriCiz();
          return h('div', { class: 'kart' },
            h('div', { class: 'satir' }, h('strong', null, tarihSaat(x.baslangic) + ' – ' + saat(x.bitis)), suresiGecti(x) ? h('span', { class: 'rozet iptal' }, 'Süresi geçti') : h('span', { class: 'rozet ' + x.durum }, RDURUM[x.durum])),
            h('div', null, x.ilanBaslik || ('İlan #' + x.ilanId)),
            h('div', { class: 'soluk' }, x.talepEdenAd, ' · ', h('a', { href: 'tel:' + telGuvenli(x.talepEdenTelefon) }, x.talepEdenTelefon)),
            x.not ? h('div', { class: 'soluk' }, x.not) : null,
            x.durum === 'bekliyor' && !suresiGecti(x) ? eylemler : null,
            h('div', { class: 'dugme-sirasi' },
              whatsappDugmesi(x.talepEdenTelefon, randevuMesaji(x)),
              x.musteriId === null ? h('button', { class: 'ikincil', onclick: async (ev) => {
                ev.target.disabled = true;
                try { const s = await istek('/randevular/' + x.id + '/musteri', { method: 'POST' }); bildir(s.yeni ? 'Müşteri eklendi' : 'Kayıtlı müşteriye bağlandı: ' + s.musteri.adSoyad); }
                catch (e) { bildir(e.message); }
                yukle();
              } }, 'Müşteriye çevir') : h('a', { class: 'dugme ikincil', href: '#/musteri/' + x.musteriId }, 'Müşteri')));
        }) : [h('div', { class: 'bos' }, 'Randevu yok.')]));
      } catch (e) { if (e.durum !== 401) liste.replaceChildren(hataKutusu(e)); }
    }
    ekranaKoy(sekmeler, liste);
    await yukle();
  }

  // ---------- bildirimler (zil) ----------
  const ILGI_ESIGI = 10; // sunucudaki IlanAnalizci.AzIlgiEsigi ile aynı
  const zilDugme = document.getElementById('zil');
  const zilSayi = document.getElementById('zil-sayi');
  const bildirimPaneli = h('div', { id: 'bildirim-paneli', role: 'dialog', 'aria-label': 'Bildirimler', hidden: true });
  document.body.appendChild(bildirimPaneli);
  let bildirimler = [];
  const okunanlar = () => { try { return new Set(JSON.parse(localStorage.getItem(OKUNAN_ANAHTARI) || '[]')); } catch { return new Set(); } };
  function sayaciGuncelle() {
    const oku = okunanlar();
    // Rozet yalnızca iş bekleyenleri sayar; ilgi gören ilanlar bilgi amaçlıdır.
    const n = bildirimler.filter((b) => b.tur !== 'ilan' && !oku.has(b.anahtar)).length;
    zilSayi.hidden = n === 0; zilSayi.textContent = n > 9 ? '9+' : String(n);
  }
  /** Bugünkü onaylı randevular, bekleyen talepler, günü gelen aramalar ve ilgi gören ama randevusu olmayan ilanlar. */
  async function bildirimleriYukle() {
    if (!oturumAcik()) { bildirimler = []; sayaciGuncelle(); return; }
    try {
      const [p, tum, aramalar] = await Promise.all([istek('/panel'), istek('/randevular'), istek('/gorusmeler/bekleyen')]);
      const simdi = new Date(), liste = [];
      p.bugunkuRandevular.filter((r) => r.durum === 'onaylandi' && new Date(r.bitis) > simdi)
        .sort((a, b) => new Date(a.baslangic) - new Date(b.baslangic)).forEach((r) => liste.push({
          anahtar: 'randevu:' + r.id + ':' + r.baslangic, tur: 'randevu', simge: '📅', href: '#/randevular',
          baslik: 'Bugün ' + saat(r.baslangic) + ' - ' + r.talepEdenAd, aciklama: r.ilanBaslik || ('İlan #' + r.ilanId) }));
      tum.filter((r) => r.durum === 'bekliyor' && !suresiGecti(r)).sort((a, b) => new Date(a.baslangic) - new Date(b.baslangic)).forEach((r) => liste.push({
        anahtar: 'talep:' + r.id, tur: 'talep', simge: '⏳', href: '#/randevular',
        baslik: 'Bekleyen talep: ' + r.talepEdenAd, aciklama: (r.ilanBaslik || ('İlan #' + r.ilanId)) + ' · ' + tarihSaat(r.baslangic) }));
      aramalar.forEach((g) => liste.push({
        anahtar: 'arama:' + g.id, tur: 'arama', simge: '📞', href: '#/musteri/' + g.musteriId,
        baslik: 'Ara: ' + g.musteriAdi, aciklama: [g.sonrakiArama === bugunMetni() ? 'Bugün aranacak' : gunMetni(g.sonrakiArama) + ' günü aranacaktı', g.not].filter(Boolean).join(' · ') }));
      const randevulu = new Set(tum.filter((r) => r.durum === 'bekliyor' || r.durum === 'onaylandi').map((r) => r.ilanId));
      p.ilanBasinaIlgi.filter((i) => i.goruntulenme >= ILGI_ESIGI && !randevulu.has(i.ilanId))
        .sort((a, b) => b.goruntulenme - a.goruntulenme).forEach((i) => liste.push({
          anahtar: 'ilan:' + i.ilanId, tur: 'ilan', simge: '📈', href: '#/ilan/' + i.ilanId,
          baslik: i.baslik, aciklama: i.goruntulenme + ' görüntülenme, ' + i.favori + ' favori' }));
      bildirimler = liste;
      // Listeden kalkan bildirimler okundu kaydından da silinir; geri gelirse yeniden "yeni" olur.
      const oku = okunanlar(), gecerli = new Set(liste.map((b) => b.anahtar));
      localStorage.setItem(OKUNAN_ANAHTARI, JSON.stringify([...oku].filter((k) => gecerli.has(k))));
      sayaciGuncelle();
    } catch { /* bildirimler yardımcı bilgidir; alınamazsa sessizce geçilir */ }
  }
  function bildirimPaneliniKapat() { bildirimPaneli.hidden = true; zilDugme.setAttribute('aria-expanded', 'false'); }
  function bildirimPaneliniAc() {
    const oku = okunanlar();
    const isler = bildirimler.filter((b) => b.tur !== 'ilan'), ilgiler = bildirimler.filter((b) => b.tur === 'ilan');
    bildirimPaneli.replaceChildren(
      h('h2', null, 'Bildirimler'),
      ...(bildirimler.length === 0 ? [h('div', { class: 'bos' }, 'Şu an yeni bildirim yok.')] :
        isler.map((b) => h('a', { class: 'bildirim ' + b.tur + (oku.has(b.anahtar) ? '' : ' yeni'), href: b.href, onclick: () => {
          bildirimPaneliniKapat();
          if (b.tur !== 'ilan') { randevuSekme = b.tur === 'talep' ? 'bekliyor' : 'onaylandi'; if (location.hash === b.href) yonlendir(); } // zaten randevulardaysa sekme değişsin
        } },
          h('span', { class: 'simge', 'aria-hidden': 'true' }, b.simge),
          h('span', { class: 'metin' }, h('strong', null, b.baslik), h('span', { class: 'soluk' }, b.aciklama))))),
      ...(ilgiler.length === 0 ? [] : [h('details', { class: 'ayrinti ilgi-ozeti' },
        h('summary', null, ilgiler.length + ' ilan ilgi görüyor ama randevu almıyor'),
        ilgiler.map((b) => h('a', { class: 'bildirim ilan', href: b.href, onclick: bildirimPaneliniKapat },
          h('span', { class: 'metin' }, h('strong', null, b.baslik), h('span', { class: 'soluk' }, b.aciklama)))))]));
    bildirimPaneli.hidden = false; zilDugme.setAttribute('aria-expanded', 'true');
    localStorage.setItem(OKUNAN_ANAHTARI, JSON.stringify(bildirimler.map((b) => b.anahtar)));
    sayaciGuncelle();
  }
  zilDugme.addEventListener('click', (e) => { e.stopPropagation(); bildirimPaneli.hidden ? bildirimPaneliniAc() : bildirimPaneliniKapat(); });
  document.addEventListener('click', (e) => { if (!bildirimPaneli.hidden && !bildirimPaneli.contains(e.target)) bildirimPaneliniKapat(); });
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape') bildirimPaneliniKapat(); });
  setInterval(bildirimleriYukle, 5 * 60 * 1000);

  // ---------- yönlendirme ----------
  const YOLLAR = [
    [/^#\/panel$/, 'panel', 'Panel', () => panelEkrani()],
    [/^#\/ilanlar$/, 'ilanlar', 'İlanlarım', () => ilanlarEkrani()],
    [/^#\/ilan-yeni$/, 'ilanlar', 'Yeni ilan', () => ilanFormEkrani(null)],
    [/^#\/ilan-duzenle\/(\d+)$/, 'ilanlar', 'İlanı düzenle', (m) => ilanFormEkrani(+m[1])],
    [/^#\/ilan\/(\d+)$/, 'ilanlar', 'İlan', (m) => ilanDetayEkrani(+m[1])],
    [/^#\/musteriler$/, 'musteriler', 'Müşteriler', () => musterilerEkrani()],
    [/^#\/musteri-yeni$/, 'musteriler', 'Yeni müşteri', () => musteriFormEkrani(null)],
    [/^#\/musteri-duzenle\/(\d+)$/, 'musteriler', 'Müşteriyi düzenle', (m) => musteriFormEkrani(+m[1])],
    [/^#\/musteri\/(\d+)$/, 'musteriler', 'Müşteri', (m) => musteriDetayEkrani(+m[1])],
    [/^#\/randevular$/, 'randevular', 'Randevular', () => randevularEkrani()]
  ];
  // Kapalı "Diğer bilgiler" içindeki geçersiz alan görünür olsun; yoksa kaydet düğmesi sessizce hiçbir şey yapmaz.
  document.addEventListener('invalid', (e) => { const d = e.target.closest('details'); if (d) d.open = true; }, true);
  function yonlendir() {
    gezinti++;
    const hash = location.hash || '#/panel';
    if (!oturumAcik()) { if (hash !== '#/giris') { location.hash = '#/giris'; return; } girisEkrani(); return; }
    if (hash === '#/giris') { location.hash = '#/panel'; return; }
    for (const [re, sayfa, baslik, fn] of YOLLAR) {
      const m = re.exec(hash);
      if (!m) continue;
      ust.hidden = false; alt.hidden = false; baslikEl.textContent = baslik;
      alt.querySelectorAll('a').forEach((a) => a.classList.toggle('aktif', a.dataset.sayfa === sayfa));
      window.scrollTo(0, 0);
      bildirimPaneliniKapat();
      bildirimleriYukle();
      korumali(() => fn(m));
      return;
    }
    location.hash = '#/panel';
  }
  document.getElementById('cikis').addEventListener('click', () => { oturumuKapat(); bildirimler = []; bildirimPaneliniKapat(); location.hash = '#/giris'; yonlendir(); });
  window.addEventListener('hashchange', yonlendir);
  yonlendir();

  if ('serviceWorker' in navigator) {
    window.addEventListener('load', () => navigator.serviceWorker.register('service-worker.js', { scope: './' }).catch(() => {}));
  }
})();
