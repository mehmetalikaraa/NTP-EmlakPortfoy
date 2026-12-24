/* Favorilerim: tarayıcıdaki kodlardan, yalnızca yayındaki ilanları gösterir. */
(function () {
  'use strict';
  var liste = document.getElementById('fav-liste'), durum = document.getElementById('fav-durum'), bos = document.getElementById('fav-bos');
  function el(ad, sinif, metin) { var e = document.createElement(ad); if (sinif) e.className = sinif; if (metin != null) e.textContent = metin; return e; }

  function satir(i) {
    var li = el('li', 'satir');
    var a = el('a', 'satir-link'); a.href = '/i/' + encodeURIComponent(i.kod);
    var kr = el('span', 'kucuk-resim');
    if (i.kapak) { var img = el('img'); img.src = i.kapak; img.alt = i.baslik; img.loading = 'lazy'; kr.appendChild(img); }
    else { var yt = el('span', 'yer-tutucu'); yt.appendChild(el('span', null, '⌂')); yt.appendChild(el('small', null, 'Fotoğraf yok')); kr.appendChild(yt); }
    var orta = el('span', 'satir-orta');
    orta.appendChild(el('span', 'satir-baslik', i.baslik));
    var oz = el('span', 'satir-ozellik');
    if (i.oda) oz.appendChild(el('span', null, i.oda));
    if (i.m2 != null) oz.appendChild(el('span', null, i.m2 + ' m²'));
    orta.appendChild(oz);
    orta.appendChild(el('span', 'satir-konum', i.konum));
    if (i.danisman) orta.appendChild(el('span', 'satir-danisman', 'Danışman: ' + i.danisman));
    var sag = el('span', 'satir-sag');
    sag.appendChild(el('span', 'satir-fiyat', i.fiyat));
    if (i.eskiFiyat) {
      var fd = el('span', 'fiyat-dustu', 'Fiyat düştü %' + i.dususYuzde + ' ');
      fd.appendChild(el('del', null, i.eskiFiyat)); sag.appendChild(fd);
    }
    sag.appendChild(el('span', 'satir-tarih', i.tarih));
    a.appendChild(kr); a.appendChild(orta); a.appendChild(sag);
    var b = el('button', 'kalp'); b.type = 'button'; b.setAttribute('data-favori-kod', i.kod);
    b.setAttribute('aria-label', 'Favorilerden çıkar: ' + i.baslik);
    li.appendChild(a); li.appendChild(b);
    window.EmlakFav.baglaKalp(b);
    return li;
  }

  function yukle() {
    var kodlar = window.EmlakFav.kodlar();
    liste.textContent = '';
    if (!kodlar.length) { durum.hidden = true; bos.hidden = false; return; }
    fetch('/favorilerim/liste?kodlar=' + encodeURIComponent(kodlar.join(',')))
      .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
      .then(function (l) {
        // Yayından kalkan ilanların kodlarını tarayıcı listesinden temizle.
        var gecerli = l.map(function (x) { return x.kod; });
        kodlar.forEach(function (k) { if (gecerli.indexOf(k) < 0) window.EmlakFav.ayarla(k, false); });
        durum.hidden = true; bos.hidden = l.length > 0;
        l.forEach(function (i) { liste.appendChild(satir(i)); });
      })
      .catch(function () { durum.textContent = 'Favoriler yüklenemedi. Lütfen sayfayı yenileyin.'; });
  }
  document.addEventListener('favori-degisti', function (e) {
    if (!e.detail.acik) { var b = document.querySelector('[data-favori-kod="' + e.detail.kod + '"]'); var li = b && b.closest('li'); if (li) li.remove(); if (!liste.children.length) bos.hidden = false; }
  });
  document.addEventListener('DOMContentLoaded', yukle);
})();
