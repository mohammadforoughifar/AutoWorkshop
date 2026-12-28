/* form-ux.js
   بهبود یکجای تجربهٔ فرم‌های اپ:
   ۱) میان‌بر F1 برای ثبت/ذخیره، F2 برای افزودن سطر و Esc برای بستن فرم
   ۲) پاک‌شدن صفر ابتدایی فیلدهای عددی با کلیک/فوکوس
   ۳) اعتبارسنجی فارسی با نمایش خطا زیر همان فیلد (بدون دست‌زدن به DOM بلیزر)
   ۴) پیام تأیید در وسط صفحه هنگام بستن فرم دارای اطلاعات ذخیره‌نشده
   ۵) به‌روزرسانی زندهٔ «معادل تومان» زیر فیلدهای ریالی
*/
(() => {
    'use strict';
    if (window.awFormUxInstalled) return;
    window.awFormUxInstalled = true;

    const FA = '۰۱۲۳۴۵۶۷۸۹';
    const fa = (v) => String(v ?? '').replace(/[0-9]/g, (d) => FA[+d]);
    const en = (v) => String(v ?? '')
        .replace(/[۰-۹]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0x06F0 + 48))
        .replace(/[٠-٩]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0x0660 + 48));
    const group = (digits) => String(digits).replace(/\B(?=(\d{3})+(?!\d))/g, '٬');

    const numericInputSelector = 'input[type="number"], input[data-money-input], input[data-numeric]';
    const isVisible = (el) => !!(el && el.getClientRects().length > 0) && getComputedStyle(el).visibility !== 'hidden';

    /* ---------------------------------------------------------------- *
     * ۲) پاک‌کردن صفر ابتدایی هنگام ورود به فیلد عددی
     * ---------------------------------------------------------------- */
    document.addEventListener('focusin', (event) => {
        const el = event.target;
        if (!(el instanceof HTMLInputElement)) return;
        if (!el.matches(numericInputSelector)) return;
        const raw = en(el.value).trim();
        if (/^-?0+(?:[.,]0+)?$/.test(raw)) {
            el.dataset.awZeroCleared = raw;
            el.value = '';
        } else if (el.value.trim() !== '') {
            // در حالت ویرایش هم عدد فعلی انتخاب می‌شود تا تایپ جایگزینش شود.
            window.setTimeout(() => { try { el.select(); } catch { /* نوع ورودی پشتیبانی نمی‌کند */ } }, 0);
        }
    }, true);

    document.addEventListener('focusout', (event) => {
        const el = event.target;
        if (!(el instanceof HTMLInputElement)) return;
        if (!el.dataset.awZeroCleared) return;
        if (el.value.trim() === '') el.value = el.dataset.awZeroCleared;
        delete el.dataset.awZeroCleared;
    }, true);

    /* ---------------------------------------------------------------- *
     * ۵) به‌روزرسانی زندهٔ «معادل تومان» زیر فیلدهای ریالی
     * ---------------------------------------------------------------- */
    function updateMoneyHint(input) {
        if (!(input instanceof HTMLInputElement)) return;
        const host = input.closest('label') ?? input.parentElement;
        const hint = host?.querySelector('[data-money-hint]');
        if (!hint) return;
        const mode = (hint.getAttribute('data-money-hint') || 'rial').toLowerCase();
        const unit = mode === 'toman' ? 'تومان' : 'ریال';
        const digits = en(input.value).replace(/[^\d]/g, '');
        if (digits === '') {
            const emptyText = `ورودی به ${unit}`;
            if (hint.textContent !== emptyText) hint.textContent = emptyText;
            hint.classList.remove('is-filled');
            return;
        }
        const amount = Number(digits);
        const text = mode === 'toman'
            ? `ورودی به تومان · معادل ${fa(group(String(amount * 10)))} ریال`
            : `ورودی به ریال · معادل ${fa(group(String(Math.floor(amount / 10))))} تومان`;
        // فقط در صورت تفاوت می‌نویسیم تا MutationObserver وارد حلقهٔ بی‌پایان نشود.
        if (hint.textContent !== text) hint.textContent = text;
        hint.classList.add('is-filled');
    }

    function refreshMoneyHints(root) {
        (root ?? document).querySelectorAll('[data-money-hint]').forEach((hint) => {
            const host = hint.closest('label') ?? hint.parentElement;
            const input = host?.querySelector('[data-money-input]');
            if (input) updateMoneyHint(input);
        });
    }

    document.addEventListener('input', (event) => {
        const el = event.target;
        if (el instanceof HTMLInputElement && el.matches('[data-money-input]')) updateMoneyHint(el);
        if (el instanceof HTMLElement) clearFieldError(el);
    }, true);
    document.addEventListener('change', (event) => {
        const el = event.target;
        if (el instanceof HTMLElement) clearFieldError(el);
    }, true);
    document.addEventListener('blur', (event) => {
        const el = event.target;
        if (el instanceof HTMLInputElement && el.matches('[data-money-input]')) updateMoneyHint(el);
    }, true);
    window.addEventListener('resize', () => positionErrors());
    document.addEventListener('scroll', () => positionErrors(), true);

    /* ---------------------------------------------------------------- *
     * ۳) اعتبارسنجی فارسی با پیام زیر همان فیلد
     * ---------------------------------------------------------------- */
    const errorLayer = document.createElement('div');
    errorLayer.className = 'aw-field-error-layer';
    errorLayer.setAttribute('aria-live', 'polite');

    const ensureLayer = () => {
        if (!errorLayer.isConnected) document.body.appendChild(errorLayer);
        return errorLayer;
    };

    function labelOf(el) {
        if (el.dataset.label) return el.dataset.label.trim();
        const aria = el.getAttribute('aria-label');
        if (aria) return aria.trim();
        const label = el.closest('label');
        if (label) {
            const clone = label.cloneNode(true);
            clone.querySelectorAll('input,select,textarea,button,[data-money-hint],.field-error,.aw-inline-error').forEach((n) => n.remove());
            const text = (clone.textContent || '').replace(/\s+/g, ' ').trim().replace(/[\s*:：]+$/, '');
            if (text) return text;
        }
        const ph = el.getAttribute('placeholder');
        return ph ? ph.trim() : 'این فیلد';
    }

    function isEmptyValue(el) {
        if (el instanceof HTMLSelectElement) {
            const emptyValues = (el.dataset.empty ?? '').split(',').map((s) => s.trim());
            return el.value === '' || emptyValues.includes(el.value);
        }
        const value = en(el.value).replace(/[\s,٬]/g, '');
        return value === '';
    }

    function describe(el, message) {
        if (!el._awErrorEl) {
            const node = document.createElement('div');
            node.className = 'aw-field-error';
            node.setAttribute('role', 'alert');
            node.textContent = message;
            ensureLayer().appendChild(node);
            el._awErrorEl = node;
            el.classList.add('aw-invalid');
            el.setAttribute('aria-invalid', 'true');
        } else {
            el._awErrorEl.textContent = message;
        }
        positionErrors();
    }

    function clearFieldError(el) {
        if (!el._awErrorEl) return;
        el._awErrorEl.remove();
        el._awErrorEl = null;
        el.classList.remove('aw-invalid');
        el.removeAttribute('aria-invalid');
    }

    function positionErrors() {
        document.querySelectorAll('.aw-invalid').forEach((el) => {
            if (!el._awErrorEl) return;
            if (!isVisible(el)) { el._awErrorEl.style.display = 'none'; return; }
            const rect = el.getBoundingClientRect();
            const node = el._awErrorEl;
            node.style.display = 'block';
            node.style.top = `${Math.round(rect.bottom + window.scrollY + 3)}px`;
            node.style.left = `${Math.round(rect.left + window.scrollX)}px`;
            node.style.maxWidth = `${Math.max(160, Math.round(rect.width))}px`;
        });
    }

    function validateField(el) {
        if (!(el instanceof HTMLElement)) return null;
        if (['checkbox', 'radio', 'hidden', 'file', 'color'].includes(el.type)) return null;
        if (el.disabled || el.readOnly || !isVisible(el)) return null;

        const label = labelOf(el);
        const required = el.hasAttribute('required') || el.hasAttribute('data-required');
        if (required && isEmptyValue(el)) return `${label} را وارد کنید.`;

        const numeric = el.type === 'number' || el.hasAttribute('data-numeric') || el.hasAttribute('data-money-input');
        if (numeric) {
            if (isEmptyValue(el)) return null;
            const raw = en(el.value).replace(/[\s,٬]/g, '');
            if (!/^-?\d+(?:\.\d+)?$/.test(raw)) return `${label} باید عدد باشد.`;
            const value = Number(raw);
            const min = el.dataset.min ?? el.getAttribute('min');
            const max = el.dataset.max ?? el.getAttribute('max');
            if (min != null && min !== '' && value < Number(en(min))) return `${label} نباید کمتر از ${fa(group(String(Math.abs(Number(en(min))))))} باشد.`;
            if (max != null && max !== '' && value > Number(en(max))) return `${label} نباید بیشتر از ${fa(group(String(Math.abs(Number(en(max))))))} باشد.`;
        }

        const message = el.dataset.invalidMessage;
        if (message && el.validity && !el.validity.valid) return message;
        return null;
    }

    function validateScope(scope) {
        if (!scope) return { ok: true };
        let firstInvalid = null;
        scope.querySelectorAll('input,select,textarea').forEach((el) => {
            const message = validateField(el);
            if (message) {
                describe(el, message);
                if (!firstInvalid) firstInvalid = el;
            } else {
                clearFieldError(el);
            }
        });
        return { ok: !firstInvalid, firstInvalid };
    }

    function clearErrors(scope) {
        (scope ?? document).querySelectorAll('.aw-invalid').forEach(clearFieldError);
    }

    function scopeOf(el) {
        return el?.closest?.('[data-validate]') ?? el?.closest?.('[role="dialog"]') ?? null;
    }

    // لایهٔ ثبت‌شده برای دکمه‌های ذخیره: پیش از رسیدن کلیک به بلیزر اعتبارسنجی می‌کنیم
    // و در صورت خطا جلوی رفت‌وبرگشت به سرور را می‌گیریم.
    document.addEventListener('click', (event) => {
        const button = event.target instanceof Element
            ? event.target.closest('button, [role="button"], input[type="submit"]')
            : null;
        if (!button || button.disabled) return;
        const scope = scopeOf(button);
        if (!scope) return;
        if (!button.matches('[data-shortcut="save"], .btn-main, .btn-primary, [type="submit"]')) return;
        if (button.dataset.skipValidation === 'true') return;

        const result = validateScope(scope);
        if (result.ok) return;

        event.preventDefault();
        event.stopImmediatePropagation();
        result.firstInvalid.scrollIntoView({ block: 'center', behavior: 'smooth' });
        try { result.firstInvalid.focus({ preventScroll: true }); } catch { /* ignore */ }
        positionErrors();
    }, true);

    /* ---------------------------------------------------------------- *
     * ۶) میان‌برهای F1 (ثبت) و F2 (افزودن سطر)
     * ---------------------------------------------------------------- */
    function openDialog() {
        const dialogs = [...document.querySelectorAll('.totall-standard-modal, .totall-product-modal, [role="dialog"], [role="alertdialog"]')]
            .filter((el) => isVisible(el)
                && !el.closest('.aw-confirm-backdrop')
                && !el.classList.contains('totall-jalali-calendar'));
        return dialogs.length ? dialogs[dialogs.length - 1] : null;
    }

    function firstVisible(scope, selector) {
        const found = [...scope.querySelectorAll(selector)].filter((el) => isVisible(el));
        return found.length ? found[found.length - 1] : null;
    }

    function commitFocusedField() {
        const el = document.activeElement;
        if (!(el instanceof HTMLElement)) return;
        if (!['INPUT', 'SELECT', 'TEXTAREA'].includes(el.tagName)) return;
        // مقدار خالی را نمی‌فرستیم؛ بلیزر نمی‌تواند آن را به عدد تبدیل کند.
        if (el instanceof HTMLInputElement && el.value.trim() === '') return;
        // بلیزر تغییر مقدار را با رویداد change متوجه می‌شود؛ پیش از کلیک برنامه‌ای آن را می‌فرستیم.
        el.dispatchEvent(new Event('change', { bubbles: true }));
    }

    document.addEventListener('keydown', (event) => {
        if (event.ctrlKey || event.altKey || event.metaKey) return;
        if (event.key !== 'F1' && event.key !== 'F2') return;
        if (document.querySelector('.aw-confirm-backdrop')) return;
        if (event.target instanceof Element && event.target.closest('.totall-jalali-calendar, .totall-palette-dialog')) return;

        const dialog = openDialog();
        const scope = dialog ?? document.querySelector('[data-validate]') ?? document.body;
        const selector = event.key === 'F1'
            ? '[data-shortcut="save"]:not(:disabled), [data-doc-register]:not(:disabled), [data-shortcut="register"]:not(:disabled)'
            : '[data-shortcut="add"]:not(:disabled), [data-doc-add-line]:not(:disabled)';

        let button = firstVisible(scope, selector);
        if (!button && event.key === 'F1') {
            // دکمه‌های نشانه‌گذاری‌شده با نقش دیگر (مثل «مرحله بعد») هدف F1 نیستند.
            button = firstVisible(scope, '.btn-main:not(:disabled):not([data-shortcut]), .btn-primary:not(:disabled):not([data-shortcut])');
            // اگر هیچ پنجره‌ای باز نیست، دکمهٔ اصلی خود صفحه هدف F1 است.
            if (!button && !dialog) button = firstVisible(document.body, '.btn-main:not(:disabled), .btn-primary:not(:disabled)');
        }
        if (!button) return;

        event.preventDefault();
        event.stopImmediatePropagation();
        commitFocusedField();
        const validationScope = scopeOf(button);
        if (validationScope) {
            const result = validateScope(validationScope);
            if (!result.ok) {
                positionErrors();
                try { result.firstInvalid.focus({ preventScroll: false }); } catch { /* ignore */ }
                return;
            }
        }
        button.click();
    }, true);

    /* ---------------------------------------------------------------- *
     * ۶.۱) میان‌بر Esc = بستن پنجرهٔ بازِ فرم (با همان تأیید «تغییرات ذخیره‌نشده»)
     * ---------------------------------------------------------------- */
    document.addEventListener('keydown', (event) => {
        if (event.key !== 'Escape' || event.ctrlKey || event.altKey || event.metaKey) return;
        // اگر تأییدیه/پالت/تقویم باز است، Esc مالِ همان لایه است.
        if (document.querySelector('.aw-confirm-backdrop, .totall-palette-dialog, .totall-jalali-calendar')) return;
        const target = event.target;
        if (target instanceof Element && target.closest('select, .totall-palette-dialog, .totall-jalali-calendar')) return;
        const dialog = openDialog();
        if (!dialog) return;
        const closeButton = dialog.querySelector('.totall-standard-modal-close, [data-modal-close]');
        if (!closeButton) return;
        event.preventDefault();
        closeButton.click();   // همین دکمه میانبر «بستن (Esc)» را روی خودش نشان می‌دهد
    }, true);

    /* ---------------------------------------------------------------- *
     * ۴) پیام تأیید در وسط صفحه (بستن فرم بدون ذخیره / تأیید عملیات)
     * ---------------------------------------------------------------- */
    function markDirty(event) {
        const host = event.target instanceof Element ? event.target.closest('[data-form-guard]') : null;
        if (host) host.dataset.dirty = '1';
    }
    document.addEventListener('input', markDirty, true);
    document.addEventListener('change', markDirty, true);
    // دکمه‌هایی که فرم را خالی/تازه می‌کنند، وضعیت «دارای تغییر» را صفر می‌کنند.
    document.addEventListener('click', (event) => {
        const resetButton = event.target instanceof Element ? event.target.closest('[data-guard-reset]') : null;
        if (!resetButton) return;
        const host = resetButton.closest('[data-form-guard]');
        if (host) delete host.dataset.dirty;
    }, true);

    // آیکن‌های خطی برای دیالوگ تأیید (جای ایموجی؛ همرنگ متن)
    const AW_ICON = {
        warning: '<svg class="aw-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M10.3 4.1 2.2 18a2 2 0 0 0 1.7 3h16.2a2 2 0 0 0 1.7-3L13.7 4.1a2 2 0 0 0-3.4 0Z"/><path d="M12 9.5v4.2M12 17h.01"/></svg>',
        help: '<svg class="aw-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="8.6"/><path d="M9.6 9.4a2.5 2.5 0 1 1 3.4 2.3c-.7.3-1 .9-1 1.6v.3"/><path d="M12 17h.01"/></svg>'
    };

    function buildConfirm({ title, message, okText, cancelText, danger }) {
        const backdrop = document.createElement('div');
        backdrop.className = 'aw-confirm-backdrop';
        backdrop.setAttribute('role', 'presentation');
        backdrop.innerHTML = `
            <div class="aw-confirm-card" role="alertdialog" aria-modal="true" aria-labelledby="aw-confirm-title" aria-describedby="aw-confirm-text">
                <div class="aw-confirm-icon" aria-hidden="true">${danger ? AW_ICON.warning : AW_ICON.help}</div>
                <h3 id="aw-confirm-title"></h3>
                <p id="aw-confirm-text"></p>
                <div class="aw-confirm-actions">
                    <button type="button" class="btn-ghost" data-act="cancel"></button>
                    <button type="button" class="aw-confirm-ok${danger ? ' is-danger' : ''}" data-act="ok"></button>
                </div>
                <span class="aw-confirm-hint">برای انصراف کلید Esc را بزنید</span>
            </div>`;
        backdrop.querySelector('#aw-confirm-title').textContent = title;
        backdrop.querySelector('#aw-confirm-text').textContent = message;
        backdrop.querySelector('[data-act="cancel"]').textContent = cancelText ?? 'انصراف';
        backdrop.querySelector('[data-act="ok"]').textContent = okText ?? 'تأیید';
        return backdrop;
    }

    function ask({ title, message, okText, cancelText, danger = true }) {
        return new Promise((resolve) => {
            const backdrop = buildConfirm({ title, message, okText, cancelText, danger });
            const previousFocus = document.activeElement;
            const finish = (value) => {
                document.removeEventListener('keydown', onKey, true);
                backdrop.remove();
                if (previousFocus instanceof HTMLElement) { try { previousFocus.focus({ preventScroll: true }); } catch { /* ignore */ } }
                resolve(value);
            };
            const onKey = (event) => {
                if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); finish(false); }
                else if (event.key === 'Enter') { event.preventDefault(); event.stopPropagation(); finish(true); }
            };
            backdrop.addEventListener('click', (event) => {
                const target = event.target instanceof Element ? event.target : null;
                const act = target?.closest('[data-act]')?.dataset.act;
                if (act === 'ok') finish(true);
                else if (act === 'cancel' || event.target === backdrop) finish(false);
            });
            document.addEventListener('keydown', onKey, true);
            document.body.appendChild(backdrop);
            backdrop.querySelector('[data-act="cancel"]').focus({ preventScroll: true });
        });
    }

    window.awFormGuard = {
        isDirty(guardId) {
            const host = document.querySelector(`[data-form-guard="${CSS.escape(guardId)}"]`);
            return !!host && host.dataset.dirty === '1';
        },
        clear(guardId) {
            const host = document.querySelector(`[data-form-guard="${CSS.escape(guardId)}"]`);
            if (host) delete host.dataset.dirty;
        },
        markDirty(guardId) {
            const host = document.querySelector(`[data-form-guard="${CSS.escape(guardId)}"]`);
            if (host) host.dataset.dirty = '1';
        },
        async confirmDiscard(guardId, title) {
            const name = title && String(title).trim() !== '' ? String(title).trim() : 'این فرم';
            if (!window.awFormGuard.isDirty(guardId)) return true;
            const ok = await ask({
                title: 'بستن بدون ذخیره؟',
                message: `اطلاعات واردشده در «${name}» ذخیره نشده است. اگر ببندید، تغییرات از دست می‌رود.`,
                okText: 'بستن بدون ذخیره',
                cancelText: 'بازگشت به فرم',
                danger: true
            });
            if (ok) window.awFormGuard.clear(guardId);
            return ok;
        },
        confirmAction(title, message, okText) {
            return ask({ title: title ?? 'تأیید عملیات', message: message ?? '', okText: okText ?? 'تأیید', cancelText: 'انصراف', danger: true });
        }
    };

    // ── هیچ عددی در پروژه اعشار ندارد: ورودی‌های عددی فقط عدد صحیح می‌پذیرند ─────
    function cleanIntegerValue(el) {
        const raw = (el.value || '').trim();
        if (!raw || raw === '-' || raw === '+') return;
        const sign = raw.startsWith('-') ? '-' : '';
        // بخش اعشاری حذف می‌شود (۹٫۵ → ۹) نه اینکه ارقامش به هم بچسبد
        const head = raw.replace(/^[-+]/, '').split(/[.,]/)[0];
        const digits = head.replace(/[^0-9]/g, '');
        const next = digits ? sign + String(parseInt(digits, 10)) : sign;
        if (next !== raw) el.value = next;
    }

    function installIntegerGuard(root) {
        (root ?? document).querySelectorAll('input[type="number"]').forEach((el) => {
            if (el.dataset.awIntegerReady === '1') return;
            el.dataset.awIntegerReady = '1';
            el.setAttribute('step', '1');
            el.addEventListener('keydown', (ev) => {
                if (ev.key === '.' || ev.key === ',' || ev.key === 'e' || ev.key === 'E') ev.preventDefault();
            });
            el.addEventListener('input', () => cleanIntegerValue(el));
            el.addEventListener('blur', () => cleanIntegerValue(el));
        });
    }

    const refreshAll = () => { refreshMoneyHints(); installIntegerGuard(); positionErrors(); };
    window.awFormUxRefresh = () => { clearErrors(); refreshAll(); };

    document.addEventListener('DOMContentLoaded', refreshAll);
    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', refreshAll);
    }
    new MutationObserver(() => window.requestAnimationFrame(refreshAll))
        .observe(document.documentElement, { childList: true, subtree: true });
})();
