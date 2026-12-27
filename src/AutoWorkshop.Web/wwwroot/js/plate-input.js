// کمک‌کننده‌های ورود پلاک: فوکوس/انتخاب کادر و هم‌سان‌سازی مقدار نمایشی با وضعیت کامپوننت.
window.autoworkshopPlate = (() => {
  function focusAndSelect(element) {
    if (!element) return;
    try { element.focus({ preventScroll: true }); } catch { try { element.focus(); } catch { return; } }
    if (typeof element.select === 'function') {
      try { element.select(); } catch { /* بعضی مرورگرها برای این نوع ورودی پشتیبانی نمی‌کنند */ }
    }
  }

  function syncValue(element, value) {
    if (!element) return;
    if (element.value !== value) element.value = value;
  }

  // داخل کادرهای پلاک: Enter نباید فرم پذیرش را ثبت کند و در کادر حرف، بالا/پایین نباید صفحه را اسکرول کند.
  document.addEventListener('keydown', event => {
    const target = event.target;
    if (!target || typeof target.closest !== 'function') return;
    if (!target.closest('.plate-input')) return;
    if (event.key === 'Enter' || event.key === 'NumpadEnter') {
      event.preventDefault();
      return;
    }
    if (!target.closest('.pi-letter')) return;
    if (event.key === 'ArrowUp' || event.key === 'ArrowDown' || event.key === ' ' || event.key === 'Spacebar') {
      event.preventDefault();
    }
  }, true);

  return { focusAndSelect, syncValue };
})();
