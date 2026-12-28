(() => {
    document.addEventListener('keydown', (event) => {
        const root = event.target instanceof Element
            ? event.target.closest('[data-totall-doc-entry]')
            : null;
        if (!root) return;

        // F1 (ثبت) و F2 (افزودن ردیف) سراسری در form-ux.js مدیریت می‌شوند.
        if (event.key !== 'Enter') return;
        const current = event.target;
        if (!(current instanceof HTMLInputElement || current instanceof HTMLSelectElement)) return;
        if (current instanceof HTMLInputElement && ['checkbox', 'radio', 'button', 'submit', 'color', 'file'].includes(current.type)) return;
        const fields = [...root.querySelectorAll('input:not([type="hidden"]):not(:disabled),select:not(:disabled),textarea:not(:disabled)')]
            .filter(el => el.getClientRects().length > 0);
        const index = fields.indexOf(current);
        if (index < 0 || index >= fields.length - 1) return;
        event.preventDefault();
        fields[index + 1].focus();
        if (fields[index + 1] instanceof HTMLInputElement && fields[index + 1].type === 'text')
            fields[index + 1].select();
    }, true);
})();
