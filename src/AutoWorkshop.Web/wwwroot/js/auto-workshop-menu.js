(() => {
    const shell = () => document.querySelector('.shell');
    const setOpen = (open) => {
        const root = shell();
        if (!root) return;
        root.classList.toggle('menu-toggled', !!open);
        document.querySelector('.menu-toggle')?.setAttribute('aria-expanded', open ? 'true' : 'false');
        document.body.classList.toggle('menu-lock', !!open && window.matchMedia('(max-width: 720px)').matches);
    };
    window.autoWorkshopMenu = {
        toggle() { setOpen(!shell()?.classList.contains('menu-toggled')); },
        close() { setOpen(false); }
    };
    // Navigation preserves the sidebar state on every section; users close it explicitly.
    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape') setOpen(false);
    });
    window.addEventListener('resize', () => {
        if (!window.matchMedia('(max-width: 720px)').matches) document.body.classList.remove('menu-lock');
    });
})();
