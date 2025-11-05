// rotator.capture.js  — Add-only, inert unless ?rotcap=1
// Safe by design: does nothing unless the URL has rotcap=1.
// Emits CustomEvent('rd:click', { detail }) on window with {button,timeMs,price,x,y,symbol,tf,src,ts}

(function () {
    try {
        // ---- Guards: flag + single init ----------------------------------------
        const params = new URLSearchParams(location.search);
        const ROTCAP_ON = params.get('rotcap') === '1';
        const DEBUG_ON = params.get('debug') === '1';
        if (!ROTCAP_ON) return;               // Inert unless explicitly enabled
        if (window.__rd_capture_init) return; // No double-init
        window.__rd_capture_init = true;

        const log = (...args) => { if (DEBUG_ON) console.log('[rd:capture]', ...args); };
        log('init');

        // ---- Resolve chart + series (non-invasive; read-only) -------------------
        // Expectation: your approved rotator exposes window.chart and window.series.
        // We will *not* mutate them.
        const chart = window.chart || window.lcChart || null;
        const series = window.series || window.candleSeries || null;

        if (!chart) { log('no chart found on window; capture inert'); return; }
        if (!series || typeof series.coordinateToPrice !== 'function') {
            log('no primary candlestick series; coordinate → price may be unavailable');
        }

        // ---- Helpers ------------------------------------------------------------
        const nowMs = () => Date.now();

        const toEpochMs = (t) => {
            // Lightweight Charts click param time can be:
            // - number (unix seconds), or
            // - businessDay object { year, month, day }
            if (typeof t === 'number' && isFinite(t)) {
                return t * 1000; // seconds → ms
            }
            if (t && typeof t === 'object' && 'year' in t && 'month' in t && 'day' in t) {
                const ms = Date.UTC(t.year, (t.month - 1), t.day, 0, 0, 0, 0);
                return ms;
            }
            return null;
        };

        const getSymbol = () => {
            // Non-invasive best-effort: try DOM, URL, or known global.
            // Adjust selectors only if you later ask for a tiny, explicit patch.
            const fromGlobal = window.currentSymbol || window.symbol || null;
            const urlSym = new URLSearchParams(location.search).get('symbol');
            const dom = document.querySelector('[data-symbol]')?.getAttribute('data-symbol')
                || document.querySelector('#symbol')?.textContent?.trim();
            return (dom || urlSym || fromGlobal || '').toString();
        };

        const getTimeframe = () => {
            const urlTf = new URLSearchParams(location.search).get('tf');
            const fromGlobal = window.currentTimeframe || window.timeframe || null;
            const dom = document.querySelector('[data-timeframe]')?.getAttribute('data-timeframe')
                || document.querySelector('#timeframe')?.textContent?.trim();
            return (dom || urlTf || fromGlobal || '').toString();
        };

        const dispatch = (payload) => {
            const detail = {
                ...payload,
                symbol: getSymbol(),
                tf: getTimeframe(),
                src: 'rotator.capture.js',
                ts: nowMs(),
            };
            window.dispatchEvent(new CustomEvent('rd:click', { detail }));
            log('event', detail);
        };

        // ---- Subscriptions (primary: chart.subscribeClick) ----------------------
        let unsubscribeClick = null;

        if (typeof chart.subscribeClick === 'function') {
            const handler = (param) => {
                // param: { time, point: {x,y}, seriesPrices? }
                if (!param || !param.point) return;
                const { x, y } = param.point;
                let price = null;
                if (series && typeof series.coordinateToPrice === 'function') {
                    try { price = series.coordinateToPrice(y); } catch { }
                }
                const timeMs = toEpochMs(param.time);
                dispatch({ button: 'left', timeMs, price, x, y });
            };
            chart.subscribeClick(handler);
            unsubscribeClick = () => { try { chart.unsubscribeClick(handler); } catch { } };
            log('using chart.subscribeClick');
        } else {
            log('chart.subscribeClick unavailable; falling back to DOM listener');
        }

        // ---- Fallback DOM listeners (also handles right-click) ------------------
        // We attach to the chart container (non-invasive). If your chart uses a
        // specific container id, we try '#chart' first, then nearest canvas parent.
        const container =
            document.querySelector('#chart') ||
            (chart?.paneWidgets && chart.paneWidgets()[0]?.getPaneCell()?.parentElement) ||
            document.querySelector('canvas')?.parentElement ||
            null;

        if (!container) { log('no chart container found; right-click capture disabled'); }

        const domLeft = (evt) => {
            if (!container) return;
            const rect = container.getBoundingClientRect();
            const x = Math.round(evt.clientX - rect.left);
            const y = Math.round(evt.clientY - rect.top);

            // Try mapping to time/price using chart/series
            let timeMs = null;
            try {
                const logical = chart.timeScale().coordinateToLogical(x);
                if (logical != null && typeof chart.timeScale().coordinateToTime === 'function') {
                    const t = chart.timeScale().coordinateToTime(x);
                    timeMs = toEpochMs(t);
                }
            } catch { }

            let price = null;
            try {
                if (series && typeof series.coordinateToPrice === 'function') {
                    price = series.coordinateToPrice(y);
                }
            } catch { }

            dispatch({ button: 'left', timeMs, price, x, y });
        };

        const domRight = (evt) => {
            if (!container) return;
            evt.preventDefault(); // only when rotcap=1 so normal app unaffected otherwise
            const rect = container.getBoundingClientRect();
            const x = Math.round(evt.clientX - rect.left);
            const y = Math.round(evt.clientY - rect.top);

            let timeMs = null;
            try {
                const t = chart?.timeScale?.().coordinateToTime?.(x);
                timeMs = toEpochMs(t);
            } catch { }

            let price = null;
            try {
                if (series && typeof series.coordinateToPrice === 'function') {
                    price = series.coordinateToPrice(y);
                }
            } catch { }

            dispatch({ button: 'right', timeMs, price, x, y });
        };

        if (container) {
            container.addEventListener('click', domLeft, true);
            container.addEventListener('contextmenu', domRight, true);
            log('DOM listeners attached (left/right)');
        }

        // ---- Cleanup on navigation (best-effort) --------------------------------
        window.addEventListener('beforeunload', () => {
            try { if (unsubscribeClick) unsubscribeClick(); } catch { }
            try { if (container) { container.removeEventListener('click', domLeft, true); } } catch { }
            try { if (container) { container.removeEventListener('contextmenu', domRight, true); } } catch { }
            log('cleanup');
        });

        log('ready');
    } catch (err) {
        // Never break your app: swallow errors; log only when debug=1
        if (new URLSearchParams(location.search).get('debug') === '1') {
            console.error('[rd:capture] init error', err);
        }
    }
})();
