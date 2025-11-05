// @ts-nocheck
// wwwroot/js/chart-refresh.js  (v1.5)
// Purpose: stable auto-refresh + one-shot fetches, new-candle signal, true play/stop/toggle,
// robust timestamp handling (ms -> s), and fitContent() to avoid zoom weirdness.
// v1.4 added: per-TF allow toggles (M15/H1/H4/D1) with localStorage + per-TF status dots.
// v1.5 adds: resilient networking (3x retry with small backoff + user-visible toast), safe recovery.
// NOTE: v1.5 is backward-compatible with v1.4 public API.

(function () {
    if (window.ChartRefresh && window.ChartRefresh.__v15__) return;

    // ---- Config (overridable via window.fx2Config) ----
    var CFG = {
        autoRefreshTFs: (window.fx2Config && Array.isArray(window.fx2Config.autoRefreshTFs))
            ? (function (a) { var s = {}; a.forEach(function (x) { s[x] = 1; }); return s; })(window.fx2Config.autoRefreshTFs)
            : { M1: 1, M5: 1 },
        minIntervalsMs: (function () {
            var d = { M1: 250, M5: 500, M15: 1000, H1: 2000, H4: 3000, D1: 5000 };
            if (window.fx2Config && window.fx2Config.minIntervalsMs) {
                for (var k in window.fx2Config.minIntervalsMs) d[k] = window.fx2Config.minIntervalsMs[k];
            }
            return d;
        })()
    };

    // === v1.4 additions: per-TF toggles state (merged with CFG.autoRefreshTFs) ===
    var TF_ALL = ['M1', 'M5', 'M15', 'H1', 'H4', 'D1'];
    var TF_EDITABLE = ['M15', 'H1', 'H4', 'D1'];
    var STORAGE_KEY = 'fx2:autoRefreshTFs:v1';
    function loadTfPrefs() {
        try {
            var raw = localStorage.getItem(STORAGE_KEY); if (!raw) return null;
            var obj = JSON.parse(raw); return obj && typeof obj === 'object' ? obj : null;
        }
        catch (e) { return null; }
    }
    function saveTfPrefs(obj) {
        try { localStorage.setItem(STORAGE_KEY, JSON.stringify(obj)); } catch (e) { }
    }
    (function mergePrefs() {
        var saved = loadTfPrefs();
        if (!saved) return;
        TF_EDITABLE.forEach(function (tf) {
            if (saved[tf] === true) CFG.autoRefreshTFs[tf] = 1;
            if (saved[tf] === false) delete CFG.autoRefreshTFs[tf];
        });
    })();

    var Z = 2147483000;

    var SEL = {
        chartId: 'chart',
        ulSymbolsId: 'symbols',
        btnPlayId: 'btnPlay',
        btnStopId: 'btnStop',
        intervalId: 'interval',
        tfBtnClass: 'tf-btn',
        statSymbolId: 'statSymbol',
        statBarsId: 'statBars',
        statLastId: 'statLast'
    };

    var API = {
        candles: (window.fx2Config && window.fx2Config.candlesUrl) || '/api/candles'
    };

    // ---- State ----
    var _symbol = 'AUD_CAD';
    var _tf = 'M1';
    var _precision = 5;
    var _isPlaying = false;
    var _timer = null;
    var _inFlight = null;         // AbortController
    var _lastSetDataCount = 0;
    var _lastBarTime = null;      // for new-candle detection (seconds or ISO string)
    var _firstPaintKey = null;    // key = symbol|tf → decides when to fitContent()

    // Status dots (global fetch + per-TF indicators)
    var _dot = null;                    // existing global corner dot
    var _tfDots = {};                   // { M1:HTMLElement, ... }
    var _tfChecks = {};                 // { M15:HTMLInputElement, ... }
    // client-side validators (per symbol|tf)
    var _etagByKey = {};       // { "AUD_CAD|M1": "\"abc123\"" }
    var _lastModByKey = {};    // { "AUD_CAD|M1": "Fri, 11 Oct 2025 19:04:43 GMT" }


    // v1.5: network failure/recovery bookkeeping (toasts)
    var _lastNetFailAt = 0;
    var _lastRecoveryToastAt = 0;

    // ---- Helpers ----
    function qs(id) { return document.getElementById(id); }
    function $$tf() { return Array.prototype.slice.call(document.getElementsByClassName(SEL.tfBtnClass)); }
    function fmt(n) { var k = Math.pow(10, _precision); return (Math.round(n * k) / k).toFixed(_precision); }

    // --- toast manager (v1.5) ---
    var Toast = (function () {
        var box;
        function ensure() {
            if (box) return box;
            box = document.createElement('div');
            box.setAttribute('aria-live', 'polite');
            var s = box.style;
            s.position = 'fixed'; s.right = '12px'; s.top = '12px'; s.zIndex = String(Z);
            s.display = 'flex'; s.flexDirection = 'column'; s.gap = '8px';
            document.body.appendChild(box);
            return box;
        }
        function show(msg, type) {
            var root = ensure();
            var el = document.createElement('div');
            el.textContent = msg;
            var es = el.style;
            es.padding = '8px 12px'; es.borderRadius = '8px'; es.fontSize = '12px'; es.lineHeight = '1.3';
            es.boxShadow = '0 2px 10px rgba(0,0,0,.25)'; es.maxWidth = '320px';
            es.border = '1px solid rgba(255,255,255,.12)';
            if (type === 'error') { es.background = '#2b1a1a'; es.color = '#ffd7d7'; }
            else if (type === 'success') { es.background = '#10251a'; es.color = '#c7f9df'; }
            else { es.background = '#0b1623'; es.color = '#e5eef7'; }
            root.appendChild(el);
            setTimeout(function () {
                try { root.removeChild(el); } catch (e) { }
            }, 3200);
        }
        return { show: show };
    })();

    // --- v1.3 global corner dot (unchanged) ---
    function ensureDot() {
        if (_dot) return _dot;
        _dot = document.createElement('div');
        _dot.title = 'Fetch status';
        var s = _dot.style;
        s.position = 'fixed';
        s.width = '9px'; s.height = '9px'; s.borderRadius = '50%';
        s.background = '#9aa0a6'; // idle
        s.boxShadow = '0 0 0 1px #d0d7de, 0 0 6px rgba(0,0,0,.15)';
        s.zIndex = String(Z);
        document.body.appendChild(_dot);
        positionDot();
        window.addEventListener('resize', positionDot, { passive: true });
        window.addEventListener('scroll', positionDot, { passive: true });
        return _dot;
    }
    function positionDot() {
        var chart = qs(SEL.chartId); if (!chart || !_dot) return;
        var r = chart.getBoundingClientRect();
        _dot.style.left = (r.right - 18) + 'px';
        _dot.style.top = (r.top + 6) + 'px';
    }
    function setDot(state) {
        ensureDot();
        _dot.style.background = state === 'fetching' ? '#1a73e8' : state === 'error' ? '#c62828' : '#9aa0a6';
    }

    // --- v1.4 per-TF dot helpers (purely visual; no breaking changes) ---
    function tfDot(tf) { return _tfDots[tf]; }
    function setTfDotState(tf, kind) {
        // kind: 'on' (currently active + allowed + playing), 'allowed' (allowed but not active), 'off'
        var el = tfDot(tf); if (!el) return;
        el.classList.remove('dot-on', 'dot-allowed');
        if (kind === 'on') el.classList.add('dot-on');
        else if (kind === 'allowed') el.classList.add('dot-allowed');
        // default CSS keeps it gray otherwise
    }
    function refreshAllTfDots() {
        TF_ALL.forEach(function (tf) {
            var allowed = !!CFG.autoRefreshTFs[tf];
            if (tf === _tf && _isPlaying && allowed) setTfDotState(tf, 'on');
            else if (allowed) setTfDotState(tf, 'allowed');
            else setTfDotState(tf, 'off');
        });
    }

    function ensureChart() {
        if (window.chart && window.series && typeof window.series.setData === 'function') return;
        if (typeof LightweightCharts === 'undefined') { console.warn('LightweightCharts not loaded.'); return; }
        var el = qs(SEL.chartId); if (!el) return;

        var chart = LightweightCharts.createChart(el, {
            layout: { background: { color: '#0B1623' }, textColor: '#D0D7DE' },
            rightPriceScale: { borderColor: '#1f2937' },
            timeScale: { borderColor: '#1f2937' },
            grid: { vertLines: { color: '#132030' }, horzLines: { color: '#132030' } }
        });
        var series = chart.addCandlestickSeries({
            upColor: '#26a69a', downColor: '#ef5350', borderVisible: false,
            wickUpColor: '#26a69a', wickDownColor: '#ef5350'
        });

        window.chart = chart;
        window.series = series;
    }

    function setActiveTfButton(tf) {
        $$tf().forEach(function (btn) {
            var is = btn.getAttribute('data-tf') === tf;
            if (is) btn.classList.add('active'); else btn.classList.remove('active');
        });
    }

    function emit(name, detail) {
        try { window.dispatchEvent(new CustomEvent(name, { detail: detail })); } catch (e) { }
    }

    function buildUrl() {
        var p = new URLSearchParams({ symbol: _symbol, tf: _tf });
        return API.candles + '?' + p.toString();
    }

    // Convert server data → lightweight-charts data
    function normalizeCandles(arr) {
        for (var i = 0; i < arr.length; i++) {
            var c = arr[i];
            if (c && c.time != null) {
                var t = c.time;
                if (typeof t === 'number') {
                    if (t > 20000000000) { c.time = Math.floor(t / 1000); }
                } else if (typeof t === 'string') {
                    var ms = Date.parse(t);
                    if (!isNaN(ms)) c.time = Math.floor(ms / 1000);
                }
            }
        }
        return arr;
    }

    function setDataAndFit(data) {
        window.series.setData(data);
        _lastSetDataCount = data.length || 0;

        var key = _symbol + '|' + _tf;
        if (_firstPaintKey !== key) {
            _firstPaintKey = key;
            try { if (window.chart && window.chart.timeScale) window.chart.timeScale().fitContent(); } catch (e) { }
        }
    }

    // === v1.5 retry wrapper (3x backoff) ===
    async function retryFetch(url, opts, attempts, backoffsMs) {
        var lastErr = null;
        for (var i = 0; i < attempts; i++) {
            try {
                var res = await fetch(url, opts);
                // Treat 304 Not Modified as a successful "no-op" so callers can handle it
                if (res.status !== 304 && !res.ok) throw new Error('HTTP ' + res.status);
                return res;
            } catch (e) {
                lastErr = e;
                if (i < attempts - 1) {
                    var base = backoffsMs[i] || 500;
                    var jitter = Math.floor(Math.random() * 120);
                    await new Promise(function (r) { setTimeout(r, base + jitter); });
                    continue;
                }
            }
        }
        throw lastErr || new Error('Network error');
    }

    async function fetchCandles() {
        // Abort any in-flight request (do not block UI)
        if (_inFlight && _inFlight.abort) { try { _inFlight.abort(); } catch (e) { } _inFlight = null; }
        setDot('fetching');

        var ac = (typeof AbortController !== 'undefined') ? new AbortController() : null;
        _inFlight = ac;

        try {
            var fetchOpts = { headers: { 'Accept': 'application/json' } };
            // add conditional headers if we have them
            var _key = _symbol + '|' + _tf;
            var _etag = _etagByKey[_key], _lm = _lastModByKey[_key];
            if (_etag) fetchOpts.headers['If-None-Match'] = _etag;
            if (_lm) fetchOpts.headers['If-Modified-Since'] = _lm;
            if (ac) fetchOpts.signal = ac.signal;

            // v1.5: retry with backoff
            // v1.6: retry with backoff + 304 support
            var res = await retryFetch(buildUrl(), fetchOpts, 3, [400, 800, 1600]);

            // capture validators for future calls (if present)
            var et = res.headers.get('ETag');
            var lm = res.headers.get('Last-Modified');
            if (et) _etagByKey[_key] = et;
            if (lm) _lastModByKey[_key] = lm;

            if (res.status === 304) {
                // nothing changed — keep current chart & stats
                setDot('idle');
                // optional tiny success toast if we had a recent failure
                if (_lastNetFailAt && Date.now() - _lastNetFailAt > 200) Toast.show('Not modified', 'success');
                return; // IMPORTANT: skip json() and exit
            }

            var data = await res.json();

            ensureChart();
            if (window.series && typeof window.series.setData === 'function') {
                if (Array.isArray(data) && data.length > 0) {
                    var norm = normalizeCandles(data);
                    setDataAndFit(norm);

                    var last = norm[norm.length - 1];
                    if (last && last.close != null) { qs(SEL.statLastId).textContent = 'Last: ' + fmt(Number(last.close)); }
                    qs(SEL.statBarsId).textContent = 'Bars: ' + String(_lastSetDataCount);
                    qs(SEL.statSymbolId).textContent = 'Symbol: ' + _symbol;

                    var t = (last.time != null) ? last.time : null;
                    if (t != null && t !== _lastBarTime) {
                        _lastBarTime = t;
                        emit('rotator:newCandle', { symbol: _symbol, tf: _tf, time: t, close: last.close });
                    }
                }
            }

            // recovery toast (only if we had a recent failure)
            var now = Date.now();
            if (_lastNetFailAt && now - _lastNetFailAt > 200 && now - _lastRecoveryToastAt > 4000) {
                Toast.show('Connection restored', 'success');
                _lastRecoveryToastAt = now;
            }
            setDot('idle');
        } catch (e) {
            if (e && e.name === 'AbortError') return; // user switched TF/symbol quickly
            console.warn('fetchCandles error:', e);
            setDot('error');

            var now = Date.now();
            _lastNetFailAt = now;
            Toast.show('Network error while fetching candles. Will keep trying…', 'error');

            // briefly show error, then return to idle look so UI doesn't feel "stuck"
            setTimeout(function () { setDot('idle'); }, 1200);
        } finally {
            _inFlight = null;
        }
    }

    function shouldAutoRefresh(tf) { return !!CFG.autoRefreshTFs[tf]; }

    function maybeRefreshNow() {
        if (!_isPlaying) return;
        if (!shouldAutoRefresh(_tf)) return;
        fetchCandles(); // non-blocking; retry/backoff handled inside
    }

    function startTimer() {
        stopTimer();
        var uiMs = Number(qs(SEL.intervalId).value || 10000);
        var minMs = CFG.minIntervalsMs[_tf] || 250;
        var ms = Math.max(minMs, uiMs);
        _timer = setInterval(maybeRefreshNow, ms);
        refreshAllTfDots();
    }
    function stopTimer() {
        if (_timer) { clearInterval(_timer); _timer = null; }
        refreshAllTfDots();
    }

    function wireTimeframes() {
        $$tf().forEach(function (btn) {
            btn.addEventListener('click', function () {
                var next = btn.getAttribute('data-tf'); if (!next) return;
                _tf = next;
                setActiveTfButton(_tf);
                emit('rotator:tfChanged', { tf: _tf, symbol: _symbol });
                _lastBarTime = null;
                _firstPaintKey = null;
                fetchCandles();                // one-shot fetch on TF change (with retry)
                if (_isPlaying) startTimer();  // re-apply min interval for new TF
                refreshAllTfDots();
            });
        });
    }

    function wirePlayStop() {
        var play = qs(SEL.btnPlayId), stop = qs(SEL.btnStopId);
        play && play.addEventListener('click', function () {
            _isPlaying = true;
            startTimer();
            maybeRefreshNow(); // prime
        });
        stop && stop.addEventListener('click', function () {
            _isPlaying = false;
            stopTimer();
        });
        var iv = qs(SEL.intervalId);
        if (iv) iv.addEventListener('change', function () {
            if (_isPlaying) startTimer();
        });
    }

    function wireSymbols() {
        var ul = qs(SEL.ulSymbolsId);
        if (!ul) return;
        ul.addEventListener('click', function (e) {
            var li = e.target && e.target.closest ? e.target.closest('li') : null;
            if (!li) return;
            var s = (li.textContent || '').trim();
            if (!s || s === _symbol) return;
            _symbol = s;
            emit('rotator:symbolChanged', { symbol: _symbol });
            _lastBarTime = null;
            _firstPaintKey = null;
            fetchCandles();
            refreshAllTfDots();
        });
    }

    function initPublic(opts) {
        opts = opts || {};
        if (opts.symbol) _symbol = opts.symbol;
        if (opts.tf) _tf = opts.tf;
        if (opts.precision != null) _precision = opts.precision;

        ensureChart();
        ensureDot();
        setActiveTfButton(_tf);

        wireTimeframes();
        wirePlayStop();
        wireSymbols();

        _lastBarTime = null;
        _firstPaintKey = null;
        fetchCandles();
        refreshAllTfDots();
    }

    // === v1.4 public hook to bind the Auto-Refresh panel ===
    function registerAutoRefreshControls(opts) {
        opts = opts || {};
        var mapDots = opts.dots || {};     // { TF: 'elementId', ... }
        var mapChecks = opts.checks || {}; // { TF: 'checkboxId', ... }

        // capture DOM refs
        TF_ALL.forEach(function (tf) {
            var id = mapDots[tf]; if (id) _tfDots[tf] = qs(id);
        });
        TF_EDITABLE.forEach(function (tf) {
            var id = mapChecks[tf]; if (!id) return;
            var el = qs(id); if (!el) return;
            _tfChecks[tf] = el;
            el.checked = !!CFG.autoRefreshTFs[tf];
            el.addEventListener('change', function () {
                if (el.checked) CFG.autoRefreshTFs[tf] = 1;
                else delete CFG.autoRefreshTFs[tf];

                var obj = {};
                TF_EDITABLE.forEach(function (k) { obj[k] = !!CFG.autoRefreshTFs[k]; });
                saveTfPrefs(obj);

                refreshAllTfDots();
            });
        });

        ['M1', 'M5'].forEach(function (tf) {
            if (_tfDots[tf]) {
                if (CFG.autoRefreshTFs[tf]) setTfDotState(tf, 'allowed');
                else setTfDotState(tf, 'off');
            }
        });

        refreshAllTfDots();
    }

    // Public API (unchanged + new)
    window.ChartRefresh = {
        init: initPublic,
        refreshNow: fetchCandles,
        start: function () { if (!_isPlaying) { _isPlaying = true; startTimer(); maybeRefreshNow(); } },
        stop: function () { if (_isPlaying) { _isPlaying = false; stopTimer(); } },
        toggle: function () { if (_isPlaying) this.stop(); else this.start(); },
        isPlaying: function () { return _isPlaying; },
        setSymbol: function (sym) { if (sym && sym !== _symbol) { _symbol = sym; emit('rotator:symbolChanged', { symbol: _symbol }); _lastBarTime = null; _firstPaintKey = null; fetchCandles(); refreshAllTfDots(); } },
        setTimeframe: function (tf) { if (tf && tf !== _tf) { _tf = tf; setActiveTfButton(_tf); emit('rotator:tfChanged', { tf: _tf }); _lastBarTime = null; _firstPaintKey = null; fetchCandles(); if (_isPlaying) startTimer(); refreshAllTfDots(); } },
        registerAutoRefreshControls: registerAutoRefreshControls,
        __v15__: true
    };
})();
