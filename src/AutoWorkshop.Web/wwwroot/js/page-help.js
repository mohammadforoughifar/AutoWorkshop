// کارت راهنما (PageHelp) را داخل کادر دید نگه می‌دارد.
// بدون وابستگی؛ روی رویداد toggle هر <details> گوش می‌دهد.
(function () {
  var PAD = 10;
  function place(details) {
    var card = details.querySelector('.page-help-card');
    if (!card) return;
    card.style.transform = '';
    var r = card.getBoundingClientRect();
    var dx = 0;
    if (r.left < PAD) dx = PAD - r.left;
    else if (r.right > window.innerWidth - PAD) dx = (window.innerWidth - PAD) - r.right;
    if (dx) card.style.transform = 'translateX(' + Math.round(dx) + 'px)';
  }
  document.addEventListener('toggle', function (e) {
    var el = e.target;
    if (!el || !el.classList || !el.classList.contains('page-help-details')) return;
    if (el.open) place(el);
  }, true);
  window.addEventListener('resize', function () {
    var open = document.querySelectorAll('.page-help-details[open]');
    for (var i = 0; i < open.length; i++) place(open[i]);
  });
  document.addEventListener('click', function (e) {
    if (!e.target.closest || e.target.closest('.page-help')) return;
    var all = document.querySelectorAll('.page-help-details[open]');
    for (var i = 0; i < all.length; i++) if (!all[i].contains(e.target)) all[i].open = false;
  });
})();
