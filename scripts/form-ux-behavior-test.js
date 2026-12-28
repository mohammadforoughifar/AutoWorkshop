/*
 * آزمون رفتار form-ux.js و money.js (بدون مرورگر، با jsdom)
 *
 * اجرا:
 *   npm install jsdom --prefix /tmp/domenv
 *   node scripts/form-ux-behavior-test.js
 *
 * مسیر require را در صورت نصب در جای دیگر اصلاح کنید.
 */
const fs = require('fs');
const { JSDOM } = require('/tmp/domenv/node_modules/jsdom');

const html = `<!DOCTYPE html><html dir="rtl"><body>
<section id="scope" data-validate data-form-guard="g1">
  <label>نام کالا *<input id="name" class="form-control" data-required data-label="نام کالا" /></label>
  <label>قیمت خرید (ریال)
    <input id="price" type="text" inputmode="numeric" data-money-input data-label="قیمت خرید" value="" />
    <small id="hint" data-money-hint>ورودی به ریال</small>
  </label>
  <label>اجرت (تومان)
    <input id="wage" type="text" data-money-input value="" />
    <small id="wage-hint" data-money-hint="toman">ورودی به تومان</small>
  </label>
  <label>تعداد *<input id="qty" type="number" min="1" data-required data-label="تعداد" value="0" /></label>
  <button type="button" class="btn-main" data-shortcut="save" id="save">ذخیره</button>
  <button type="button" class="btn-ghost" data-shortcut="add" id="add">افزودن ردیف</button>
</section>
<div id="dialog" role="dialog"><button type="button" class="btn-main" data-shortcut="save" id="dialog-save">ذخیرهٔ دیالوگ</button></div>
</body></html>`;

const dom = new JSDOM(html, { runScripts: 'outside-only', pretendToBeVisual: true, url: 'http://localhost/' });
const { window } = dom;
const { document } = window;

// --- shims for jsdom gaps ---
window.Element.prototype.getClientRects = function () { return [{ width: 100, height: 20, top: 10, left: 10, bottom: 30, right: 110 }]; };
window.Element.prototype.scrollIntoView = function () {};
if (!window.CSS) window.CSS = {};
window.CSS.escape = (s) => String(s).replace(/["\\\]]/g, '\\$&');
window.Blazor = { addEventListener() {} };

for (const f of ['src/AutoWorkshop.Web/wwwroot/js/money.js', 'src/AutoWorkshop.Web/wwwroot/js/form-ux.js']) {
    window.eval(fs.readFileSync(f, 'utf8'));
}

let pass = 0, fail = 0;
const check = (name, cond, extra) => { if (cond) { pass++; console.log('  ok   ' + name); } else { fail++; console.log('  FAIL ' + name + (extra !== undefined ? '  -> ' + JSON.stringify(extra) : '')); } };
const type = (el, value) => { el.value = value; el.dispatchEvent(new window.Event('input', { bubbles: true })); };
const key = (k, target) => (target || document.body).dispatchEvent(new window.KeyboardEvent('keydown', { key: k, bubbles: true, cancelable: true }));

console.log('۱) جداکنندهٔ سه‌رقمی و راهنمای تومان');
const price = document.getElementById('price');
type(price, '1500000');
check('مبلغ با جداکننده', price.value === '1,500,000', price.value);
check('راهنمای ریال→تومان', document.getElementById('hint').textContent === 'ورودی به ریال · معادل ۱۵۰٬۰۰۰ تومان', document.getElementById('hint').textContent);
type(price, '۱۵۰۰');            // ارقام فارسی
check('ارقام فارسی پذیرفته می‌شود', price.value === '1,500', price.value);
type(price, '007');              // صفر ابتدایی حذف
check('صفر ابتدایی حذف می‌شود', price.value === '7', price.value);
const wage = document.getElementById('wage');
type(wage, '25000');
check('حالت تومان→ریال', document.getElementById('wage-hint').textContent === 'ورودی به تومان · معادل ۲۵۰٬۰۰۰ ریال', document.getElementById('wage-hint').textContent);

console.log('۲) پاک‌شدن صفر با فوکوس');
const qty = document.getElementById('qty');
check('مقدار اولیه صفر', qty.value === '0');
qty.dispatchEvent(new window.FocusEvent('focusin', { bubbles: true }));
check('صفر پاک شد', qty.value === '', qty.value);
qty.dispatchEvent(new window.FocusEvent('focusout', { bubbles: true }));
check('صفر بازگشت در صورت خالی‌بودن', qty.value === '0', qty.value);

console.log('۳) اعتبارسنجی فارسی زیر فیلد');
const save = document.getElementById('save');
let clicked = 0;
save.addEventListener('click', () => { clicked++; });
save.click();
const errors = [...document.querySelectorAll('.aw-field-error')].map(e => e.textContent);
check('کلیک بلاک شد', clicked === 0, clicked);
check('خطای نام کالا', errors.includes('نام کالا را وارد کنید.'), errors);
check('خطای تعداد (کمتر از ۱)', errors.includes('تعداد نباید کمتر از ۱ باشد.'), errors);
check('فیلد خطادار علامت می‌خورد', document.getElementById('name').classList.contains('aw-invalid'));
console.log('    پیام‌ها:', JSON.stringify(errors));

document.getElementById('name').value = 'لنت ترمز';
document.getElementById('name').dispatchEvent(new window.Event('input', { bubbles: true }));
type(document.getElementById('qty'), '2');
save.click();
check('پس از اصلاح، ذخیره اجرا شد', clicked === 1, clicked);
check('خطاها پاک شدند', document.querySelectorAll('.aw-field-error').length === 0, document.querySelectorAll('.aw-field-error').length);

console.log('۴) میان‌بر F1 و F2');
clicked = 0;
let dialogClicks = 0;
document.getElementById('dialog-save').addEventListener('click', () => { dialogClicks++; });
key('F1');
check('F1 دکمهٔ ذخیرهٔ پنجرهٔ باز را می‌زند', dialogClicks === 1, dialogClicks);
// پنجره را از DOM برمی‌داریم تا حالت «بدون دیالوگ» هم آزمایش شود
document.getElementById('dialog').remove();
key('F1');
check('F1 بدون پنجره، دکمهٔ اصلی صفحه را می‌زند', clicked === 1, clicked);
let added = 0;
document.getElementById('add').addEventListener('click', () => { added++; });
key('F2');
check('F2 ردیف اضافه می‌کند', added === 1, added);

console.log('۵) پیام تأیید وسط صفحه');
const guard = document.getElementById('scope');
document.getElementById('name').dispatchEvent(new window.Event('input', { bubbles: true }));
check('فرم کثیف شد', window.awFormGuard.isDirty('g1'));
(async () => {
    const pending = window.awFormGuard.confirmDiscard('g1', 'فرم کالا');
    await new Promise(r => setTimeout(r, 30));
    const backdrop = document.querySelector('.aw-confirm-backdrop');
    check('پیام وسط صفحه باز شد', !!backdrop);
    check('عنوان درست', backdrop && backdrop.querySelector('#aw-confirm-title').textContent === 'بستن بدون ذخیره؟');
    check('متن شامل نام فرم', backdrop && backdrop.querySelector('#aw-confirm-text').textContent.includes('فرم کالا'));
    const centered = backdrop && backdrop.className.includes('aw-confirm-backdrop');
    check('لایهٔ تمام‌صفحه', !!centered);
    backdrop.querySelector('[data-act="cancel"]').click();
    check('انصراف → false', (await pending) === false);
    check('فرم همچنان کثیف', window.awFormGuard.isDirty('g1'));

    const pending2 = window.awFormGuard.confirmDiscard('g1', 'فرم کالا');
    await new Promise(r => setTimeout(r, 30));
    document.querySelector('.aw-confirm-backdrop [data-act="ok"]').click();
    check('تأیید → true', (await pending2) === true);
    check('پس از تأیید تمیز شد', !window.awFormGuard.isDirty('g1'));

    const clean = await window.awFormGuard.confirmDiscard('g1', 'فرم کالا');
    check('فرم تمیز بدون پیام بسته می‌شود', clean === true);

    console.log(`\nنتیجه: ${pass} موفق، ${fail} ناموفق`);
    process.exit(fail ? 1 : 0);
})();
