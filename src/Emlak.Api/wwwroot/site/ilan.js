/* İlan detayı: fotoğraf galerisi (düğme, klavye, dokunmatik) ve randevu formu. Vanilla JS, animasyonsuz. */
(function () {
  'use strict';
  var kok = document.getElementById('ilan-detay'); if (!kok) return;
  var kod = kok.getAttribute('data-kod');

  /* ---- Galeri ---- */
  var galeri = document.getElementById('galeri');
  if (galeri) {
    var resim = document.getElementById('galeri-resim'), sayac = document.getElementById('galeri-sayac');
    var kucukler = Array.prototype.slice.call(galeri.querySelectorAll('.galeri-kucuk'));
    var adet = parseInt(galeri.getAttribute('data-adet'), 10) || 1, su = 0;
    var baslik = resim.alt.replace(/ - fotoğraf \d+$/, '');
    var kaynaklar = kucukler.map(function (k) { return k.getAttribute('data-src'); });
    if (!kaynaklar.length) kaynaklar = [resim.getAttribute('src')];

    function git(n) {
      if (adet < 2) return;
      su = (n + adet) % adet;
      resim.src = kaynaklar[su]; resim.alt = baslik + ' - fotoğraf ' + (su + 1);
      sayac.textContent = (su + 1) + ' / ' + adet;
      kucukler.forEach(function (k, i) {
        var sec = i === su; k.classList.toggle('secili', sec); k.setAttribute('aria-current', sec ? 'true' : 'false');
        if (sec && k.scrollIntoView) { var s = k.parentNode; s.scrollLeft = k.offsetLeft - (s.clientWidth - k.clientWidth) / 2; }
      });
      // sonraki görseli önceden yükle
      var p = new Image(); p.src = kaynaklar[(su + 1) % adet];
    }
    var on = document.getElementById('galeri-onceki'), sn = document.getElementById('galeri-sonraki');
    if (on) on.addEventListener('click', function () { git(su - 1); });
    if (sn) sn.addEventListener('click', function () { git(su + 1); });
    kucukler.forEach(function (k, i) { k.addEventListener('click', function () { git(i); }); });

    document.addEventListener('keydown', function (e) {
      var t = e.target && e.target.tagName;
      if (t === 'INPUT' || t === 'TEXTAREA' || t === 'SELECT' || e.altKey || e.ctrlKey || e.metaKey) return;
      if (e.key === 'ArrowLeft') { git(su - 1); e.preventDefault(); }
      else if (e.key === 'ArrowRight') { git(su + 1); e.preventDefault(); }
    });

    // Dokunmatik kaydırma: yatay hareket baskınsa ve yeterince uzunsa fotoğraf değişir.
    var ana = galeri.querySelector('.galeri-ana'), x0 = null, y0 = null;
    ana.addEventListener('touchstart', function (e) { var t = e.changedTouches[0]; x0 = t.clientX; y0 = t.clientY; }, { passive: true });
    ana.addEventListener('touchend', function (e) {
      if (x0 === null) return;
      var t = e.changedTouches[0], dx = t.clientX - x0, dy = t.clientY - y0; x0 = null;
      if (Math.abs(dx) > 40 && Math.abs(dx) > Math.abs(dy) * 1.5) git(su + (dx < 0 ? 1 : -1));
    }, { passive: true });
  }

  /* ---- Alt çubuk (dar ekran): randevu bölümü görününce ya da geçilince gizlenir ---- */
  var cubuk = document.getElementById('alt-cubuk'), randevu = document.getElementById('randevu');
  if (cubuk && randevu && window.IntersectionObserver) {
    new IntersectionObserver(function (l) {
      var e = l[l.length - 1];
      cubuk.hidden = e.isIntersecting || e.boundingClientRect.top < 0;
    }, { rootMargin: '0px 0px -120px 0px' }).observe(randevu);
  }

  /* ---- Randevu ---- */
  var form = document.getElementById('randevu-form'); if (!form) return;
  var tarih = document.getElementById('r-tarih'), slotlar = document.getElementById('slotlar'), gonder = document.getElementById('randevu-gonder');
  var mesaj = document.getElementById('randevu-mesaj'), basari = document.getElementById('randevu-basari');
  var secili = null;

  function goster(metin, ok) { mesaj.textContent = metin; mesaj.className = 'mesaj ' + (ok ? 'ok' : 'hata'); mesaj.hidden = false; }
  function gizle() { mesaj.hidden = true; }
  function hataMetni(r, j) {
    if (r.status === 429) return (j && j.detail) || 'Çok fazla istek gönderdiniz. Lütfen biraz bekleyip tekrar deneyin.';
    if (j && j.errors) { var l = []; Object.keys(j.errors).forEach(function (k) { l = l.concat(j.errors[k]); }); if (l.length) return l.join(' '); }
    return (j && (j.detail || j.title)) || 'Bir hata oluştu. Lütfen tekrar deneyin.';
  }

  function gunYaz(d) { return d.getFullYear() + '-' + ('0' + (d.getMonth() + 1)).slice(-2) + '-' + ('0' + d.getDate()).slice(-2); }
  /** İlk açılışta seçili günde boş saat yoksa, boş saati olan ilk güne (en fazla 14 gün) atlar. */
  function ilkMusaitGunuBul() {
    var gun = new Date(tarih.value + 'T12:00:00'), deneme = 0, maks = tarih.max;
    function dene() {
      return fetch('/i/' + encodeURIComponent(kod) + '/slotlar?tarih=' + gunYaz(gun)).then(function (r) { return r.ok ? r.json() : []; }).then(function (l) {
        if (l.length || ++deneme > 14) return;
        gun.setDate(gun.getDate() + 1);
        if (maks && gunYaz(gun) > maks) return;
        tarih.value = gunYaz(gun); return dene();
      });
    }
    return dene().catch(function () {});
  }

  function slotlariYukle(sonrakiMesajKalsin) {
    secili = null; gonder.disabled = true;
    if (!sonrakiMesajKalsin) gizle();
    slotlar.textContent = 'Saatler yükleniyor...';
    if (!tarih.value) { slotlar.textContent = 'Önce bir gün seçin.'; return Promise.resolve(); }
    return fetch('/i/' + encodeURIComponent(kod) + '/slotlar?tarih=' + encodeURIComponent(tarih.value))
      .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
      .then(function (liste) {
        slotlar.textContent = '';
        if (!liste.length) { slotlar.textContent = 'Bu gün için boş saat yok. Başka bir gün seçin.'; return; }
        liste.forEach(function (s) {
          var b = document.createElement('button'); b.type = 'button'; b.className = 'slot'; b.textContent = s.etiket;
          b.setAttribute('role', 'radio'); b.setAttribute('aria-checked', 'false');
          b.addEventListener('click', function () {
            secili = s.baslangic;
            Array.prototype.forEach.call(slotlar.children, function (x) { x.setAttribute('aria-checked', 'false'); });
            b.setAttribute('aria-checked', 'true'); gonder.disabled = false; gizle();
          });
          slotlar.appendChild(b);
        });
      })
      .catch(function () { slotlar.textContent = 'Saatler alınamadı. Lütfen sayfayı yenileyin.'; });
  }
  tarih.addEventListener('change', function () { slotlariYukle(false); });

  var ad = document.getElementById('r-ad'), tel = document.getElementById('r-telefon'), not = document.getElementById('r-not'), web = document.getElementById('r-web');
  form.addEventListener('submit', function (e) {
    e.preventDefault(); gizle();
    if (!secili) { goster('Lütfen bir saat seçin.', false); return; }
    if (ad.value.trim().length < 2) { goster('Lütfen adınızı ve soyadınızı yazın.', false); ad.focus(); return; }
    var rakam = tel.value.replace(/\D/g, '');
    if (!/^[0-9+()\-\s]+$/.test(tel.value) || rakam.length < 10 || rakam.length > 15) { goster('Telefon numarası geçersiz. Örnek: 0532 000 00 00', false); tel.focus(); return; }
    gonder.disabled = true;
    fetch('/i/' + encodeURIComponent(kod) + '/randevu', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ad: ad.value.trim(), telefon: tel.value.trim(), baslangic: secili, not: not.value.trim() || null, web: web.value })
    }).then(function (r) {
      return r.json().catch(function () { return {}; }).then(function (j) {
        if (r.ok) { form.hidden = true; basari.hidden = false; basari.setAttribute('tabindex', '-1'); basari.focus(); return; }
        if (r.status === 409) { return slotlariYukle(true).then(function () { goster('Bu saat az önce doldu, başka saat seçin.', false); }); }
        goster(hataMetni(r, j), false); gonder.disabled = !secili;
      });
    }).catch(function () { goster('Bağlantı hatası. İnternetinizi kontrol edip tekrar deneyin.', false); gonder.disabled = !secili; });
  });
  document.getElementById('randevu-yeni').addEventListener('click', function () {
    basari.hidden = true; form.hidden = false; not.value = ''; slotlariYukle(false);
  });
  ilkMusaitGunuBul().then(function () { slotlariYukle(false); });
})();

/* Konum haritası (Leaflet + OpenStreetMap; konum girilmiş ilanlarda). Galeri ve randevudan sonra, onlardan bağımsız yüklenir. */
(function () {
  'use strict';
  var kutu = document.getElementById('ilan-harita'); if (!kutu) return;
  var LEAFLET = '/lib/leaflet/leaflet', SURUM = '?v=1.9.4';

  /** Harita yüklenemezse açılan bölüm boş kalmasın. */
  function yuklenemedi() { kutu.textContent = 'Harita yüklenemedi.'; kutu.style.height = 'auto'; kutu.style.border = '0'; }

  function ekle(etiket, ozellikler) {
    return new Promise(function (tamam, hata) {
      var e = document.createElement(etiket);
      Object.keys(ozellikler).forEach(function (k) { e[k] = ozellikler[k]; });
      e.onload = tamam; e.onerror = hata;
      document.head.appendChild(e);
    });
  }

  function ciz() {
    var nokta = [parseFloat(kutu.getAttribute('data-enlem')), parseFloat(kutu.getAttribute('data-boylam'))];
    var harita = L.map(kutu, { scrollWheelZoom: false, zoomAnimation: false, fadeAnimation: false, markerZoomAnimation: false }).setView(nokta, 14);
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap katkıcıları' }).addTo(harita);
    // Nokta yaklaşık olduğu için işaretçi yerine evin içinde bulunduğu bölge çizilir (yarıçap metre).
    L.circle(nokta, { radius: 400, interactive: false }).addTo(harita);
  }

  function yukle() {
    Promise.all([ekle('link', { rel: 'stylesheet', href: LEAFLET + '.css' + SURUM }), ekle('script', { src: LEAFLET + '.js' + SURUM })])
      .then(ciz).catch(yuklenemedi);
  }

  // Kapalı bölümde kutunun boyutu sıfırdır; harita bölüm ilk açıldığında yüklenir ve kurulur.
  document.getElementById('konum-bolumu').addEventListener('toggle', yukle, { once: true });
})();
