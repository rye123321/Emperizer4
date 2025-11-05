// @ts-nocheck
// wwwroot/js/hotkeys.js  (v1.3)
// - Space detection: e.code==='Space' OR e.key===' '
// - Uses ChartRefresh.toggle()
// - Beep only when Play is ON, deduped + throttled

(function () {
    if (window.FX2Hotkeys && window.FX2Hotkeys.__v13__) return;

    var TF_ORDER = ['D1', 'H4', 'H1', 'M15', 'M5', 'M1'];
    var CFG = {
        newCandleBeep: (window.fx2Config && window.fx2Config.newCandleBeep === false) ? false : true,
        requireFocusForBeep: true,
        beepThrottleMs: 400,
        crossBeep: true,
        crossBeepHz: 1200,
        crossThrottleMs: 500
    };

    var Beep = (function () {
        var ctx = null, out = null, ok = false, lastAt = 0;
        function ensure() { if (ctx) return ctx; var A = window.AudioContext || window.webkitAudioContext; if (!A) return null; ctx = new A(); out = ctx.createGain(); out.connect(ctx.destination); return ctx; }
        async function resume() { var c = ensure(); if (!c) return; if (c.state === 'suspended') { try { await c.resume(); } catch (e) { } } ok = true; }
        function play(hz, ms, gain) {
            var now = Date.now(); if (now - lastAt < CFG.beepThrottleMs) return; lastAt = now;
            var c = ensure(); if (!c || !ok || c.state !== 'running') return;
            var o = c.createOscillator(), g = c.createGain();
            o.type = 'sine'; o.frequency.value = hz || 1000;
            g.gain.setValueAtTime(gain == null ? 0.08 : gain, c.currentTime);
            g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + (ms == null ? 80 : ms) / 1000);
            o.connect(g).connect(out); o.start(); o.stop(c.currentTime + (ms == null ? 80 : ms) / 1000 + 0.02);
        }
        return { resume, play };
    })();

    // --- Desktop Notification helper (optional) ---
    var Notify = (function () {
        function can() { return 'Notification' in window; }
        function request() {
            if (!can()) return Promise.resolve(false);
            if (Notification.permission === 'granted') return Promise.resolve(true);
            if (Notification.permission === 'denied') return Promise.resolve(false);
            return Notification.requestPermission().then(function (p) { return p === 'granted'; });
        }
        function show(title, body) {
            if (!can() || Notification.permission !== 'granted') return false;
            try {
                new Notification(title, { body: body, tag: 'fx2-cross', renotify: false }); // one clean toast
                return true;
            } catch (e) { return false; }
        }
        return { request, show };
    })();


    function getActiveTf() {
        var btns = Array.prototype.slice.call(document.getElementsByClassName('tf-btn'));
        var active = btns.find(function (b) { return b.classList.contains('active'); });
        return active ? active.getAttribute('data-tf') : 'M1';
    }
    function cycleTf(dir) {
        var tf = getActiveTf();
        var idx = TF_ORDER.indexOf(tf);
        if (idx === -1) return;
        var nextIdx = (dir > 0) ? Math.max(0, idx - 1) : Math.min(TF_ORDER.length - 1, idx + 1);
        var next = TF_ORDER[nextIdx];
        if (window.ChartRefresh && typeof window.ChartRefresh.setTimeframe === 'function') window.ChartRefresh.setTimeframe(next);
    }

    // Beep only when playing
    var lastBeepKey = '';
    window.addEventListener('rotator:newCandle', function (e) {
        if (!CFG.newCandleBeep) return;
        if (!window.ChartRefresh || typeof window.ChartRefresh.isPlaying !== 'function' || !window.ChartRefresh.isPlaying()) return;
        if (CFG.requireFocusForBeep && document.visibilityState !== 'visible') return;

        var d = e && e.detail || {};
        var key = (d.symbol || '?') + '|' + (d.tf || '?') + '|' + String(d.time);
        if (key === lastBeepKey) return;
        lastBeepKey = key;
        Beep.play(1000, 70, 0.09);
    });

// Single beep when a line crossing occurs (from price-lines.js)
var _lastCrossKey = '';
window.addEventListener('pricelines:cross', function (e) {
    if (!CFG.crossBeep) return;
    if (CFG.requireFocusForBeep && document.visibilityState !== 'visible') return;

    var d = e && e.detail || {};
    // Compose a short-lived de-dupe key to avoid rapid repeats
    var k = (d.symbol || '?') + '|' + (d.which || '?') + '|' + String(d.level) + '|' + String(d.price);
    if (k === _lastCrossKey) return;
    _lastCrossKey = k;
    setTimeout(function () { _lastCrossKey = ''; }, CFG.crossThrottleMs || 500);

    // Play one short tone
    Beep.resume && Beep.resume();
    Beep.play(CFG.crossBeepHz || 1200, 80, 0.11);
    // Pop a desktop notification if the tab is in background
    if (document.visibilityState !== 'visible') {
        var title = (d.symbol || 'Level') + ' crossed';
        var body = (d.which || 'level') + ' @ ' + (d.level != null ? d.level : '?');
        Notify && Notify.show && Notify.show(title, body);
    }
}, { passive: true });

    window.addEventListener('keydown', function (e) {
        var tag = (e.target && e.target.tagName) ? e.target.tagName.toLowerCase() : '';
        if (tag === 'input' || tag === 'textarea' || e.altKey || e.metaKey || e.ctrlKey) return;

        // SPACE (robust)
        if (e.code === 'Space' || e.key === ' ') {
            e.preventDefault();
            Beep.resume();
            if (window.ChartRefresh && typeof window.ChartRefresh.toggle === 'function') window.ChartRefresh.toggle();
            return;
        }
        if (e.key === 'r' || e.key === 'R') {
            e.preventDefault();
            Beep.resume();
            if (window.ChartRefresh && typeof window.ChartRefresh.refreshNow === 'function') window.ChartRefresh.refreshNow();
            return;
        }
        if (e.key === 'ArrowUp') { e.preventDefault(); Beep.resume(); cycleTf(+1); return; }
        if (e.key === 'ArrowDown') {
            e.preventDefault(); Beep.resume();
            cycleTf(-1); return;
        }

        // N = enable desktop notifications
        if (e.key === 'n' || e.key === 'N') {
            e.preventDefault();
            Notify && Notify.request && Notify.request();
            return;
        }

    }); // end keydown

    window.FX2Hotkeys = { __v13__: true };

})();
