/*!
 * fa-digits — تبدیل خودکار ارقام لاتین به فارسی در متن‌های نمایشی.
 * فقط گره‌های متنی را تغییر می‌دهد؛ value/attributeهای فرم دست‌نخورده می‌مانند
 * تا @bind بلازور و ورودی‌های عددی سالم بمانند.
 *
 * برای خروج یک عنصر از تبدیل: data-fa-digits="off"
 */
(function () {
    'use strict';
    if (window.__faDigitsInstalled) return;
    window.__faDigitsInstalled = true;

    var MAP = { '0': '۰', '1': '۱', '2': '۲', '3': '۳', '4': '۴', '5': '۵', '6': '۶', '7': '۷', '8': '۸', '9': '۹' };
    var SKIP_TAGS = { SCRIPT: 1, STYLE: 1, NOSCRIPT: 1, INPUT: 1, TEXTAREA: 1, CODE: 1, PRE: 1, KBD: 1, SAMP: 1, SVG: 1 };
    var ASCII_DIGIT = /[0-9]/;
    var pending = [];
    var scheduled = false;

    function skipped(node) {
        var el = node.parentElement;
        while (el) {
            if (SKIP_TAGS[el.tagName] === 1) return true;
            if (el.isContentEditable) return true;
            if (el.getAttribute && el.getAttribute('data-fa-digits') === 'off') return true;
            el = el.parentElement;
        }
        return false;
    }

    function convert(node) {
        var text = node.nodeValue;
        if (!text || !ASCII_DIGIT.test(text)) return;
        node.nodeValue = text.replace(/[0-9]/g, function (d) { return MAP[d]; });
    }

    function visit(node) {
        if (node.nodeType === 3) {
            if (!skipped(node)) convert(node);
            return;
        }
        if (node.nodeType !== 1) return;
        if (SKIP_TAGS[node.tagName] === 1) return;
        if (node.getAttribute && node.getAttribute('data-fa-digits') === 'off') return;
        var walker = document.createTreeWalker(node, NodeFilter.SHOW_TEXT, null);
        var current;
        while ((current = walker.nextNode())) {
            if (!skipped(current)) convert(current);
        }
    }

    function flush() {
        scheduled = false;
        var batch = pending;
        pending = [];
        for (var i = 0; i < batch.length; i++) visit(batch[i]);
    }

    function queue(node) {
        pending.push(node);
        if (scheduled) return;
        scheduled = true;
        if (window.requestAnimationFrame) window.requestAnimationFrame(flush);
        else setTimeout(flush, 16);
    }

    function start() {
        visit(document.body);

        var observer = new MutationObserver(function (mutations) {
            for (var i = 0; i < mutations.length; i++) {
                var mutation = mutations[i];
                if (mutation.type === 'characterData') {
                    queue(mutation.target);
                    continue;
                }
                for (var j = 0; j < mutation.addedNodes.length; j++) {
                    var added = mutation.addedNodes[j];
                    if (added.nodeType === 3 || added.nodeType === 1) queue(added);
                }
            }
        });

        observer.observe(document.body, { childList: true, subtree: true, characterData: true });

        // پس از هر بار رندر بلازور هم یک پاس کامل می‌زنیم (ارزان است و گره‌های جاافتاده را می‌گیرد).
        if (window.Blazor && window.Blazor.addEventListener) {
            window.Blazor.addEventListener('enhancedload', function () { visit(document.body); });
        }
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();

    // برای استفادهٔ دستی/تست
    window.faDigitsRefresh = function () { visit(document.body); };
})();
