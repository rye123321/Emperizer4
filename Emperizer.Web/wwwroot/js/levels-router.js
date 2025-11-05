// @ts-nocheck
// wwwroot/js/levels-router.js  (v1.1)
// Scope lines per (symbol|tf) + persist to localStorage. Restores on switch and on reload.

(function () {
    if (window.LevelsRouter && window.LevelsRouter.__v11__) return;

    var LS_KEY = 'fx2.levels.v1';
    var STORE = (function load() {
        try {
            var raw = localStorage.getItem(LS_KEY);
            var obj = raw ? JSON.parse(raw) : null;
            return (obj && typeof obj === 'object') ? obj : Object.create(null);
        } catch (e) { return Object.create(null); }
    })();

    var current = {
        symbol: 'AUD_CAD',
        tf: 'M1',
        precision: 5,
        lastVals: null
    };

    function keyOf(sym, tf) { return (sym || '') + '|' + (tf || ''); }
    function saveStore() { try { localStorage.setItem(LS_KEY, JSON.stringify(STORE)); } catch (e) { } }

    function applyForCurrentKey() {
        var k = keyOf(current.symbol, current.tf);
        var saved = STORE[k];

        if (saved && saved.alert != null && saved.target != null && saved.phantom != null) {
            try {
                if (window.PriceLines) {
                    window.PriceLines.clear();
                    window.PriceLines.init({
                        chartRootId: 'chart',
                        symbol: current.symbol,
                        precision: saved.precision != null ? saved.precision : current.precision,
                        direction: saved.direction || 'Long',
                        values: { alert: saved.alert, target: saved.target, phantom: saved.phantom }
                    });
                    current.lastVals = saved;
                }
            } catch (e) { console.warn('LevelsRouter apply error:', e); }
        } else {
            try { if (window.PriceLines) window.PriceLines.clear(); } catch (e) { }
            current.lastVals = null;
        }
    }

    function persistCurrent() {
        if (!current.lastVals) return;
        STORE[keyOf(current.symbol, current.tf)] = Object.assign({}, current.lastVals);
        saveStore();
    }

    // Capture initial set & subsequent edits (v2.2 now emits on init)
    window.addEventListener('pricelines:updated', function (e) {
        var d = e && e.detail; if (!d) return;
        current.lastVals = {
            direction: d.direction || 'Long',
            alert: d.alert, target: d.target, phantom: d.phantom,
            precision: current.precision || 5
        };
        persistCurrent();
    });

    // On clear: forget this key
    window.addEventListener('pricelines:cleared', function () {
        delete STORE[keyOf(current.symbol, current.tf)];
        saveStore();
        current.lastVals = null;
    });

    // Track symbol/timeframe from rotator
    window.addEventListener('rotator:symbolChanged', function (e) {
        persistCurrent(); // save old before switching
        current.symbol = (e && e.detail && e.detail.symbol) || current.symbol;
        applyForCurrentKey();
    });
    window.addEventListener('rotator:tfChanged', function (e) {
        persistCurrent(); // save old before switching
        current.tf = (e && e.detail && e.detail.tf) || current.tf;
        applyForCurrentKey();
    });

    // Restore for the default key on load
    document.addEventListener('DOMContentLoaded', function () {
        applyForCurrentKey();
    });

    // Console helpers
    window.LevelsRouter = {
        dump() { try { return JSON.parse(JSON.stringify(STORE)); } catch (e) { return {}; } },
        clearAll() {
            for (var k in STORE) delete STORE[k];
            saveStore();
            try { if (window.PriceLines) window.PriceLines.clear(); } catch (e) { }
            current.lastVals = null;
        },
        __v11__: true
    };
})();
