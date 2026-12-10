/* Ortak: tarayıcıda favori listesi (localStorage) + kalp düğmeleri. Vanilla JS. */
(function () {
  'use strict';
  var ANAHTAR = 'emlak_favoriler';

  function oku() {
    try { var v = JSON.parse(localStorage.getItem(ANAHTAR) || '[]'); return Array.isArray(v) ? v.filter(function (x) { return typeof x === 'string'; }) : []; }
    catch (e) { return []; }
  }
  function yaz(l) { try { localStorage.setItem(ANAHTAR, JSON.stringify(l)); } catch (e) { /* özel mod vb. */ } }

  var Fav = {
    var: function (kod) { return oku().indexOf(kod) >= 0; },
    ayarla: function (kod, acik) {
      var l = oku().filter(function (k) { return k !== kod; });
      if (acik) l.push(kod);
      yaz(l); Fav.sayac();
    },
    kodlar: oku,
    sayac: function () {
      var el = document.getElementById('favori-sayi'); if (!el) return;
      var n = oku().length; el.textContent = n; el.hidden = n === 0;
    },
    /** Sunucuya (çerezle tanınan ziyaretçi) idempotent ekle/kaldır gönderir; başarısızsa null döner. */
    gonder: function (kod, acik) {
      return fetch('/i/' + encodeURIComponent(kod) + '/favori?durum=' + (acik ? 'ekle' : 'kaldir'), { method: 'POST', credentials: 'same-origin' })
        .then(function (r) {
          if (r.status === 429) { alert('Çok fazla istek. Lütfen biraz bekleyin.'); return null; }
          if (r.status === 404) { alert('Bu ilan artık yayında değil.'); Fav.ayarla(kod, false); return null; }
          if (!r.ok) return null;
          return r.json();
        }).catch(function () { return null; });
    },
    cizKalp: function (b, acik) {
      b.setAttribute('aria-pressed', acik ? 'true' : 'false');
      b.classList.toggle('aktif', acik);
      var ikon = b.querySelector('.kalp-ikon'), metin = b.querySelector('.favori-metin');
      if (ikon) ikon.textContent = acik ? '♥' : '♡'; else b.textContent = acik ? '♥' : '♡';
      if (metin) metin.textContent = acik ? 'Favorilerde' : 'Favoriye ekle';
      if (b.classList.contains('kalp')) b.title = acik ? 'Favorilerden çıkar' : 'Favorilere ekle';
    },
    baglaKalp: function (b) {
      var kod = b.getAttribute('data-favori-kod');
      if (b.getAttribute('data-sunucu-favori') === '1') Fav.ayarla(kod, true);   // sunucudaki durum tarayıcıya yansır
      Fav.cizKalp(b, Fav.var(kod));
      b.addEventListener('click', function () {
        var yeni = !Fav.var(kod);
        b.disabled = true;
        Fav.gonder(kod, yeni).then(function (j) {
          if (j) { Fav.ayarla(kod, j.favori); }
          Fav.cizKalp(b, Fav.var(kod));
          document.dispatchEvent(new CustomEvent('favori-degisti', { detail: { kod: kod, acik: Fav.var(kod) } }));
        }).then(function () { b.disabled = false; });
      });
    }
  };
  window.EmlakFav = Fav;

  document.addEventListener('DOMContentLoaded', function () {
    Fav.sayac();
    Array.prototype.forEach.call(document.querySelectorAll('[data-favori-kod]'), Fav.baglaKalp);
  });
})();
