/*
 * ویزارد تعریف کالا — کلید Esc پنجرهٔ تعریف/ویرایش کالا را می‌بندد.
 * دکمهٔ «انصراف (Esc)» همان دکمهٔ data-pw-cancel است تا رفتار یکسان بماند
 * (تأیید دورریختن تغییرات هم از همان مسیر فرم‌گارد عبور می‌کند).
 */
(function () {
    'use strict';
    document.addEventListener('keydown', function (event) {
        if (event.key !== 'Escape') return;
        var wizard = document.querySelector('[data-product-wizard]');
        if (!wizard) return;
        var cancel = wizard.querySelector('[data-pw-cancel]');
        if (!cancel) return;
        event.preventDefault();
        cancel.click();
    });
})();
