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

  var kutu = document.getElementById('filtre-kutu');
  if (kutu && window.matchMedia('(min-width:760px)').matches) kutu.open = true;

  function bosOlanlariKapat(form) {
    Array.prototype.forEach.call(form.elements, function (e) { if (e.name && e.value === '') e.disabled = true; });
  }
  var f = document.getElementById('filtre-form');
  if (f) f.addEventListener('submit', function () { bosOlanlariKapat(f); });

  var s = document.getElementById('sirala-form'), sec = document.getElementById('f-sirala');
  if (s && sec) {
    sec.addEventListener('change', function () { bosOlanlariKapat(s); s.submit(); });
    s.addEventListener('submit', function () { bosOlanlariKapat(s); });
  }
})();
