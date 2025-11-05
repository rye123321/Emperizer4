// file: wwwroot/js/rotator.js
(function () {
    function onReady(fn) { if (document.readyState !== 'loading') fn(); else document.addEventListener('DOMContentLoaded', fn); }
    onReady(boot);

    function $(id) { return document.getElementById(id); }
    function pick(obj, keys, fallback) {
        for (var i = 0; i < keys.length; i++) { var k = keys[i]; if (obj && obj[k] != null && obj[k] !== '') return obj[k]; }
        return fallback;
    }
    function fetchJson(url) {
        return fetch(url, { cache: 'no-store' }).then(function (r) {
            if (!r.ok) throw new Error('HTTP ' + r.status + ' for ' + url);
            return r.json();
        });
    }

    // precision rules: FX=4, JPY pairs=3, stocks/index=2
    function priceFormatFor(sym) {
        var S = (sym || '').toUpperCase();
        if (S.indexOf('JPY') >= 0) return { type: 'price', precision: 3, minMove: 0.001 };
        // if it looks like FX (AUD_USD style) use 4, else assume index/stock
        if (S.indexOf('_') >= 0) return { type: 'price', precision: 4, minMove: 0.0001 };
        return { type: 'price', precision: 2, minMove: 0.01 };
    }

    function normalizeCandleTime(v) {
        if (v == null) return null;
        if (v instanceof Date) return Math.floor(v.getTime() / 1000);
        if (typeof v === 'number') return v >= 1e12 ? Math.floor(v / 1000) : Math.floor(v);
        var t = Date.parse(v); return isNaN(t) ? null : Math.floor(t / 1000);
    }

    function boot() {
        // guards
        var needIds = ['symbols', 'statSymbol', 'statBars', 'statLast', 'interval', 'search', 'chart', 'wm'];
        for (var i = 0; i < needIds.length; i++) { if (!$(needIds[i])) throw new Error('Missing #' + needIds[i]); }
        if (!window.LightweightCharts || typeof LightweightCharts.createChart !== 'function') {
            throw new Error('LightweightCharts library missing');
        }

        // state
        var allSymbols = [], viewSymbols = [], tf = 'M1', idx = 0, timer = null;

        // UI refs
        var $symbols = $('symbols'), $statSymbol = $('statSymbol'), $statBars = $('statBars'), $statLast = $('statLast'),
            $interval = $('interval'), $search = $('search'), $chart = $('chart'), $wm = $('wm');

        if (!$chart.style.height || $chart.clientHeight < 40) { $chart.style.height = '520px'; }

        // chart
        var chartApi = LightweightCharts.createChart($chart, {
            layout: { background: { color: '#0f172a' }, textColor: '#cbd5e1' },
            rightPriceScale: { borderVisible: true },
            timeScale: { timeVisible: true, secondsVisible: false, borderVisible: true },
            grid: { vertLines: { color: 'rgba(148,163,184,0.12)' }, horzLines: { color: 'rgba(148,163,184,0.12)' } },
            crosshair: { mode: LightweightCharts.CrosshairMode.Normal },
            handleScroll: { mouseWheel: true, pressedMouseMove: true },
            handleScale: { mouseWheel: true, pinch: true, axisPressedMouseMove: true }
        });
        var series = chartApi.addCandlestickSeries();

        window.chart = chartApi; window.series = series;

        function resize() { chartApi.applyOptions({ width: $chart.clientWidth, height: $chart.clientHeight }); }
        window.addEventListener('resize', resize); resize();

        function setStatus(sym, barCount, lastClose, precision) {
            $statSymbol.textContent = 'Symbol: ' + (sym || '—');
            $statBars.textContent = 'Bars: ' + (barCount != null ? barCount : '—');
            var txt = (typeof lastClose === 'number' && isFinite(lastClose)) ? lastClose.toFixed(precision) : '—';
            $statLast.textContent = 'Last: ' + txt;
        }
        function updateWatermark(sym) { if ($wm) $wm.textContent = 'EMPERIZER · ' + (sym || '—') + ' · ' + tf; }

        function selectTfButton() {
            var btns = document.querySelectorAll('.tf-btn');
            for (var j = 0; j < btns.length; j++) btns[j].classList.remove('active');
            var btn = document.querySelector('.tf-btn[data-tf="' + tf + '"]'); if (btn) btn.classList.add('active');
        }
        function buildSymbolsList() {
            $symbols.innerHTML = '';
            for (var i = 0; i < viewSymbols.length; i++) {
                (function (i) {
                    var s = viewSymbols[i];
                    var li = document.createElement('li');
                    var btn = document.createElement('button');
                    btn.textContent = s.symbol;
                    btn.className = 'symbol-btn' + (i === idx ? ' active' : '');
                    btn.addEventListener('click', function () { stop(); idx = i; highlightActive(); rotateTo(idx); });
                    li.appendChild(btn); $symbols.appendChild(li);
                })(i);
            }
        }
        function highlightActive() {
            var buttons = $symbols.querySelectorAll('.symbol-btn');
            for (var j = 0; j < buttons.length; j++) buttons[j].classList.remove('active');
            if (buttons[idx]) buttons[idx].classList.add('active');
        }

        function loadCandles(sym) {
            var url = '/api/candles?symbol=' + encodeURIComponent(sym) + '&tf=' + encodeURIComponent(tf) + '&count=500';
            return fetchJson(url).then(function (raw) {
                if (!Array.isArray(raw)) throw new Error('Candles response is not an array');

                var candles = raw.map(function (c) {
                    var t = normalizeCandleTime(pick(c, ['time', 'timestamp', 'ts', 'date', 'datetime'], null));
                    return {
                        time: t,
                        open: +pick(c, ['open', 'o'], NaN),
                        high: +pick(c, ['high', 'h'], NaN),
                        low: +pick(c, ['low', 'l'], NaN),
                        close: +pick(c, ['close', 'c'], NaN)
                    };
                }).filter(function (c) {
                    return typeof c.time === 'number' && isFinite(c.time) && isFinite(c.open) && isFinite(c.high) && isFinite(c.low) && isFinite(c.close);
                }).sort(function (a, b) { return a.time - b.time; });

                if (!candles.length) throw new Error('No usable candles returned');

                // apply precision per symbol
                var pf = priceFormatFor(sym);
                series.applyOptions({ priceFormat: pf });

                series.setData(candles);
                chartApi.timeScale().fitContent();

                var last = candles[candles.length - 1];
                setStatus(sym, candles.length, last.close, pf.precision);
                updateWatermark(sym);

                // ---------- NEW: tell watermark.js the active symbol ----------
                window.dispatchEvent(new CustomEvent('rotator:symbolChanged', { detail: { symbol: sym } }));
                // ----------------------------------------------------------------

                setTimeout(function () {
                    if (!$chart.clientWidth || !$chart.clientHeight) { $chart.style.height = '520px'; }
                    chartApi.applyOptions({ width: $chart.clientWidth, height: $chart.clientHeight });
                    chartApi.timeScale().fitContent();
                }, 0);
            });
        }

        function rotateTo(i) {
            if (!viewSymbols.length) return Promise.resolve();
            var s = viewSymbols[i];
            return loadCandles(s.symbol).catch(function (err) {
                console.error('loadCandles failed:', err);
                setStatus(s.symbol, 0, null, 2);
                alert('Failed to load candles for ' + s.symbol + ': ' + (err && err.message ? err.message : err));
            });
        }

        function play() {
            stop();
            var ms = Math.max(500, parseInt($interval.value || '10000', 10) || 10000);
            timer = setInterval(function () {
                if (!viewSymbols.length) return;
                idx = (idx + 1) % viewSymbols.length; highlightActive(); rotateTo(idx);
            }, ms);
        }
        function stop() { if (timer) { clearInterval(timer); timer = null; } }

        // wire UI
        var btnPlay = $('btnPlay'), btnStop = $('btnStop');
        if (btnPlay) btnPlay.addEventListener('click', play);
        if (btnStop) btnStop.addEventListener('click', stop);
        var tfBtns = document.querySelectorAll('.tf-btn');
        for (var j = 0; j < tfBtns.length; j++) {
            (function (btn) {
                btn.addEventListener('click', function () { tf = btn.getAttribute('data-tf'); selectTfButton(); rotateTo(idx); });
            })(tfBtns[j]);
        }
        $search.addEventListener('input', function () {
            var q = ($search.value || '').trim().toUpperCase();
            viewSymbols = q ? allSymbols.filter(function (s) { return s.symbol.toUpperCase().indexOf(q) !== -1; }) : allSymbols.slice();
            idx = 0; buildSymbolsList(); highlightActive();
        });

        // instruments (primary + fallback)
        fetchJson('/api/instruments').catch(function (e) {
            console.warn('Primary /api/instruments failed:', e && e.message ? e.message : e);
            return fetchJson('/api/markets/instruments');
        }).then(function (list) {
            if (!Array.isArray(list)) throw new Error('Instruments response is not an array');
            allSymbols = list.map(function (x) {
                var sym = pick(x, ['symbol', 'Symbol', 'symbo1', 'Symbo1', 'ticker', 'pair', 'code', 'id'], null);
                var nam = pick(x, ['name', 'Name', 'display', 'title'], sym);
                return { symbol: sym, name: nam };
            }).filter(function (x) { return !!x.symbol; });

            if (!allSymbols.length) throw new Error('No usable instruments (symbol field missing)');

            viewSymbols = allSymbols.slice();
            idx = 0; buildSymbolsList(); highlightActive(); selectTfButton(); return rotateTo(idx);
        }).catch(function (err) {
            console.error('Init failed:', err);
            alert('Rotator init failed: ' + (err && err.message ? err.message : err));
        });

        // optional debug helpers
        var d1 = $('btnDebugOverlay'); if (d1) d1.addEventListener('click', debugOverlay);
        var d2 = $('btnFixSize'); if (d2) d2.addEventListener('click', fixSizeNudge);

        function debugOverlay() {
            var old = document.getElementById('overlayChartBox'); if (old) old.remove();
            var box = document.createElement('div');
            box.id = 'overlayChartBox';
            box.style.position = 'fixed'; box.style.right = '16px'; box.style.bottom = '16px';
            box.style.width = '900px'; box.style.height = '420px'; box.style.zIndex = 2147483647;
            box.style.border = '1px solid #334155'; box.style.background = '#0f172a'; box.style.boxShadow = '0 8px 24px rgba(0,0,0,.4)';
            document.body.appendChild(box);
            var overlayChart = LightweightCharts.createChart(box, {
                layout: { background: { color: '#0f172a' }, textColor: '#cbd5e1' },
                grid: { vertLines: { color: 'rgba(148,163,184,.12)' }, horzLines: { color: 'rgba(148,163,184,.12)' } },
                timeScale: { timeVisible: true, secondsVisible: false }
            });
            var overlaySeries = overlayChart.addCandlestickSeries();

            var sym = (viewSymbols[idx] && viewSymbols[idx].symbol) ? viewSymbols[idx].symbol : null;
            if (!sym) { alert('No symbol selected'); return; }

            fetchJson('/api/candles?symbol=' + encodeURIComponent(sym) + '&tf=' + tf + '&count=500')
                .then(function (data) {
                    var candles = data.map(function (c) {
                        var t = normalizeCandleTime(pick(c, ['time', 'timestamp', 'ts', 'date', 'datetime'], null));
                        return { time: t, open: +pick(c, ['open', 'o'], NaN), high: +pick(c, ['high', 'h'], NaN), low: +pick(c, ['low', 'l'], NaN), close: +pick(c, ['close', 'c'], NaN) };
                    }).filter(function (c) { return typeof c.time === 'number' && isFinite(c.time); }).sort(function (a, b) { return a.time - b.time; });
                    overlaySeries.setData(candles);
                    overlayChart.timeScale().fitContent();
                    alert('Overlay drawn with ' + candles.length + ' candles');
                }).catch(function (e) { console.error('overlay failed', e); alert('Overlay failed: ' + (e && e.message ? e.message : e)); });
        }
        function fixSizeNudge() {
            if (!$chart.clientHeight || !$chart.clientWidth) { $chart.style.height = '520px'; $chart.style.minHeight = '520px'; }
            chartApi.applyOptions({ width: $chart.clientWidth, height: $chart.clientHeight });
            chartApi.timeScale().fitContent();
            alert('Chart sized to ' + $chart.clientWidth + ' x ' + $chart.clientHeight);
        }
    }
})();
