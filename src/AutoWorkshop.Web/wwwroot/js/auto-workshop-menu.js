(() => {
    const STORE_KEY = 'aw-menu-open';
    const isMobile = () => window.matchMedia('(max-width: 720px)').matches;
    const shell = () => document.querySelector('.shell');
    const readStored = () => {
        try { return sessionStorage.getItem(STORE_KEY) === '1'; } catch { return false; }
    };
    const store = (open) => {
        try {
            if (open) sessionStorage.setItem(STORE_KEY, '1');
            else sessionStorage.removeItem(STORE_KEY);
        } catch { }
    };
    const apply = (open) => {
        const root = shell();
        if (!root) return;
        root.classList.toggle('menu-toggled', !!open);
        document.querySelector('.menu-toggle')?.setAttribute('aria-expanded', open ? 'true' : 'false');
        document.body.classList.toggle('menu-lock', !!open && isMobile());
    };
    // هر تغییر وضعیت (کاربر) ذخیره می‌شود تا با جابه‌جایی صفحه‌ها منو بسته نشود.
    const setOpen = (open) => {
        apply(open);
        store(open);
    };

    window.autoWorkshopMenu = {
        toggle() { setOpen(!shell()?.classList.contains('menu-toggled')); },
        close() { setOpen(false); }
    };

    // منوی سایدبار با هر ناوبری دوباره رندر می‌شود؛ وضعیت باز بودن را برمی‌گردانیم
    // تا کلیک روی زیرمنوها (جابه‌جایی صفحه) باعث بسته شدن منو نشود.
    let restoring = false;
    const restore = () => {
        if (restoring) return;
        const root = shell();
        if (!root) return;
        const wantOpen = readStored();
        if (wantOpen === root.classList.contains('menu-toggled')) return;
        restoring = true;
        apply(wantOpen);
        setTimeout(() => { restoring = false; }, 0);
    };
    let timer = 0;
    const scheduleRestore = () => {
        clearTimeout(timer);
        timer = setTimeout(() => { restore(); setTimeout(restore, 120); setTimeout(restore, 400); }, 20);
    };

    document.addEventListener('DOMContentLoaded', scheduleRestore);
    document.addEventListener('enhancedload', scheduleRestore);
    window.addEventListener('pageshow', scheduleRestore);
    new MutationObserver((records) => {
        if (restoring) return;
        if (records.some((r) => r.addedNodes.length || r.removedNodes.length)) scheduleRestore();
    }).observe(document.documentElement, { childList: true, subtree: true });

    // Escape منو را می‌بندد؛ کاربر خودش منو را می‌بندد.
    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape') setOpen(false);
    });
    window.addEventListener('resize', () => {
        if (!isMobile()) document.body.classList.remove('menu-lock');
    });

    scheduleRestore();
})();
