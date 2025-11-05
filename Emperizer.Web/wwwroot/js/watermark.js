// watermark.js — Lightweight Charts watermark controller (symbol only)
(function () {
    'use strict';

    function hasChart() {
        return !!(window.chart && typeof window.chart.applyOptions === 'function');
    }
    function toText(symbol) {
        return String(symbol || '').toUpperCase();
    }

    function setWatermarkSymbol(symbol) {
        if (!hasChart()) { console.warn('[wm] window.chart not ready'); return; }
        chart.applyOptions({
            watermark: {
                visible: true,
                text: toText(symbol),
                color: 'rgba(255,255,255,0.06)',
                fontSize: 72,                 // “not too too big”
                horzAlign: 'center',
                vertAlign: 'center'
            }
        });
    }
    window.setWatermarkSymbol = setWatermarkSymbol;

    // update on every symbol change
    window.addEventListener('rotator:symbolChanged', function (e) {
        setWatermarkSymbol(e.detail && e.detail.symbol);
    });

    // best-effort initial set from "Symbol: XXX_YYY" status
    function tryInitFromStatus() {
        var hit = Array.from(document.querySelectorAll('body *'))
            .find(function (el) { return /Symbol:\s*[A-Z_]+/.test(el.textContent || ''); });
        var m = hit && hit.textContent.match(/Symbol:\s*([A-Z_]+)/);
        if (m) setWatermarkSymbol(m[1]);
    }
    if (document.readyState !== 'loading') tryInitFromStatus();
    else document.addEventListener('DOMContentLoaded', tryInitFromStatus);
})();
