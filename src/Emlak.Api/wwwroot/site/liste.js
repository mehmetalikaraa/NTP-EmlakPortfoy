/* Ana sayfa: il -> ilçe bağımlı seçim, boş parametreleri adresten çıkar, sıralamayı hemen uygula. */
(function () {
  'use strict';
  var il = document.getElementById('f-il'), ilce = document.getElementById('f-ilce');
  function ilceleriSuz() {
    if (!il || !ilce) return;
    var secili = il.value.toLocaleLowerCase('tr');
    Array.prototype.forEach.call(ilce.options, function (o) {
      if (!o.value) return;
      var uygun = !secili || (o.getAttribute('data-il') || '').toLocaleLowerCase('tr') === secili;
      o.hidden = !uygun; o.disabled = !uygun;
      if (!uygun && o.selected) ilce.value = '';
    });
  }
  if (il) { il.addEventListener('change', ilceleriSuz); ilceleriSuz(); }

  function bosOlanlariKapat(form) {
    Array.prototype.forEach.call(form.elements, function (e) { if (e.name && e.value === '') e.disabled = true; });
  }
  var f = document.getElementById('filtre-form');
  if (f) {
    f.addEventListener('submit', function () { bosOlanlariKapat(f); });
    // Kapalı bölümdeki hatalı alan tarayıcı uyarısını gösteremez; bölümü aç.
    f.addEventListener('invalid', function (e) { var d = e.target.closest('details'); if (d) d.open = true; }, true);
  }
  // Geri tuşuyla dönülünce kapatılan boş alanlar yeniden kullanılabilsin.
  window.addEventListener('pageshow', function (e) {
    if (e.persisted) Array.prototype.forEach.call(document.querySelectorAll('form :disabled'), function (x) { x.disabled = false; });
    ilceleriSuz();
  });

  var s = document.getElementById('sirala-form'), sec = document.getElementById('f-sirala');
  if (s && sec) {
    sec.addEventListener('change', function () { bosOlanlariKapat(s); s.submit(); });
    s.addEventListener('submit', function () { bosOlanlariKapat(s); });
  }
})();
