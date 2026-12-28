window.moneyInput = (() => {
  function normalizeDigits(value) {
    return String(value ?? '')
      .replace(/[۰-۹]/g, c => String.fromCharCode(48 + c.charCodeAt(0) - 0x06F0))
      .replace(/[٠-٩]/g, c => String.fromCharCode(48 + c.charCodeAt(0) - 0x0660));
  }

  function format(value) {
    const digits = normalizeDigits(value).replace(/\D/g, '').replace(/^0+(?=\d)/, '');
    return digits.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  }

  function digitCount(value) {
    return (normalizeDigits(value).match(/\d/g) || []).length;
  }

  function formatElement(element) {
    const oldValue = element.value;
    const oldPosition = element.selectionStart ?? oldValue.length;
    const digitsBeforeCaret = digitCount(oldValue.slice(0, oldPosition));
    const formatted = format(oldValue);
    if (formatted === oldValue) return;

    element.value = formatted;
    let newPosition = 0;
    if (digitsBeforeCaret > 0) {
      let seen = 0;
      newPosition = formatted.length;
      for (let i = 0; i < formatted.length; i++) {
        if (/\d/.test(formatted[i]) && ++seen === digitsBeforeCaret) {
          newPosition = i + 1;
          break;
        }
      }
    }
    try { element.setSelectionRange(newPosition, newPosition); } catch { /* برخی مرورگرها برای نوع input پشتیبانی نمی‌کنند. */ }
  }

  // رویداد input قبل از blur/change اتفاق می‌افتد؛ بنابراین جداکننده همان لحظه تایپ می‌نشیند.
  // فاز capture استفاده می‌شود تا مقدار قالب‌بندی‌شده پیش از هندلر رویدادِ بلیزر دیده شود.
  document.addEventListener('input', event => {
    const target = event.target;
    if (target instanceof HTMLInputElement && target.matches('[data-money-input]')) {
      formatElement(target);
    }
  }, true);

  return { format, formatElement };
})();
