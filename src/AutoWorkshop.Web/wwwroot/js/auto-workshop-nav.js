// حفظ وضعیت باز/بستهٔ گروه‌های منوی کنار (سایدبار) بین جابه‌جایی صفحه‌ها.
// منو در چیدمان به‌صورت <details> رندر می‌شود و چیدمان SSR استاتیک است؛ با هر ناوبری
// DOM دوباره ساخته می‌شود و همهٔ گروه‌ها بسته می‌شدند. این اسکریپت انتخاب کاربر را
// در localStorage نگه می‌دارد و بعد از هر ناوبری/رندر دوباره اعمال می‌کند.
(() => {
    const STATE_KEY = 'aw-nav-open-groups';
    let applying = false;
    let applyTimer = 0;

    const readState = () => {
        try { return JSON.parse(localStorage.getItem(STATE_KEY) || '{}') || {}; } catch { return {}; }
    };
    const writeState = (state) => {
        try { localStorage.setItem(STATE_KEY, JSON.stringify(state)); } catch { }
    };
    const has = (obj, key) => Object.prototype.hasOwnProperty.call(obj, key);
    const groups = () => Array.from(document.querySelectorAll('details[data-nav-key]'));

    const applyState = () => {
        const nodes = groups();
        if (!nodes.length) return;
        const state = readState();
        let changed = false;
        applying = true;
        try {
            for (const node of nodes) {
                const key = node.dataset.navKey;
                if (!key) continue;
                // گروهی که صفحهٔ جاری داخل آن است هرگز بسته نمی‌ماند تا کاربر گم نشود.
                const holdsActive = !!node.querySelector('a.active');
                const target = holdsActive ? true : (has(state, key) ? !!state[key] : node.open);
                if (node.open !== target) node.open = target;
                if (state[key] !== target) { state[key] = target; changed = true; }
            }
            if (changed) writeState(state);
        } finally {
            setTimeout(() => { applying = false; }, 0);
        }
    };

    const scheduleApply = () => {
        clearTimeout(applyTimer);
        applyTimer = setTimeout(() => {
            applyState();
            // رندر دوبارهٔ Blazor ممکن است کمی بعد از ناوبری برسد.
            setTimeout(applyState, 120);
            setTimeout(applyState, 400);
        }, 20);
    };

    // فقط انتخاب کاربر ذخیره می‌شود (نه تغییرهای خودکار DOM در هنگام رندر دوباره،
    // که قبلاً باعث می‌شد وضعیت «بسته» ذخیره شود و منو پس از کلیک بسته بماند).
    document.addEventListener('click', (event) => {
        const summary = event.target instanceof Element ? event.target.closest('summary') : null;
        if (!summary) return;
        const node = summary.parentElement;
        if (!(node instanceof HTMLDetailsElement) || !node.dataset.navKey) return;
        setTimeout(() => {
            const state = readState();
            state[node.dataset.navKey] = node.open;
            writeState(state);
        }, 0);
    }, true);

    document.addEventListener('enhancedload', scheduleApply);
    document.addEventListener('DOMContentLoaded', scheduleApply);
    window.addEventListener('pageshow', scheduleApply);

    // ناوبری این سامانه DOM را در همان صفحه بازسازی می‌کند و رویداد enhancedload هم
    // همیشه نمی‌رسد؛ بنابراین ریشهٔ سند را رصد می‌کنیم (خودش هیچ‌وقت جایگزین نمی‌شود)
    // تا هر بازسازی منو دوباره وضعیت را اعمال کند. applyState خودش idempotent است.
    let observed = false;
    const observe = () => {
        if (observed) return;
        observed = true;
        new MutationObserver((records) => {
            if (applying) return;
            if (records.some((r) => r.addedNodes.length || r.removedNodes.length)) scheduleApply();
        }).observe(document.documentElement, { childList: true, subtree: true });
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', observe, { once: true });
    } else {
        observe();
    }
    scheduleApply();
})();
