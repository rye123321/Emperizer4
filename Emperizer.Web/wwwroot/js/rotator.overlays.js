// rotator.overlays.js — Add-only; inert unless ?rotovl=1
// Listens for rd:click (from rotator.capture.js) and draws labeled price lines:
//  - 1st LEFT click  -> Alert
//  - 2nd LEFT click  -> Target
//  - RIGHT click     -> toggle Phantom
// Safe: no changes to your approved rotator.js; read-only access to window.chart/series.

(function () {
    try {
        const params = new URLSearchParams(location.search);
        const OVL_ON = params.get('rotovl') === '1';
        const DEBUG_ON = params.get('debug') === '1';
        if (!OVL_ON) return;
        if (window.__rd_overlays_init) return;
        window.__rd_overlays_init = true;

        const log = (...a) => { if (DEBUG_ON) console.log('[rd:ovl]', ...a); };
        log('init');

        // Resolve chart + primary candle series (read-only)
        const chart = window.chart || window.lcChart || null;
        const series = window.series || window.candleSeries || null;
        if (!chart || !series) {
            log('no chart/series found; overlays inert');
            return;
        }

        // Trackers
        let alertLine = null;
        let targetLine = null;
        let phantomLine = null;
        let lastSymbol = null;
        let lastTf = null;

        // Helpers
        const L = window.LightweightCharts;
        const LineStyle = (L && L.LineStyle) ? L.LineStyle : { Solid: 0, Dotted: 1, Dashed: 2, LargeDashed: 3, SparseDotted: 4 };

        const toTitle = (name, price) => {
            if (price == null || !isFinite(price)) return name;
            // keep short label; price formatting left to chart price scale
            return `${name}`;
        };

        const createLine = (price, title, style, color) => {
            if (price == null || !isFinite(price)) return null;
            try {
                const line = series.createPriceLine({
                    price,
                    title: toTitle(title, price),
                    color: color || undefined,           // leave default theme if not provided
                    lineStyle: style,
                    lineWidth: 2,
                    axisLabelVisible: true,
                    titleBackgroundColor: undefined,     // use chart defaults
                });
                return line;
            } catch (e) {
                log('createPriceLine failed', e);
                return null;
            }
        };

        const removeLine = (line) => {
            try { line && series.removePriceLine(line); } catch { }
        };

        const clearAll = () => {
            removeLine(alertLine); alertLine = null;
            removeLine(targetLine); targetLine = null;
            removeLine(phantomLine); phantomLine = null;
            log('cleared overlays');
        };

        // Clear when symbol/timeframe changes between events (best-effort, non-invasive)
        const ensureContext = (sym, tf) => {
            if (!sym && !tf) return; // nothing to compare
            if (lastSymbol == null && lastTf == null) {
                lastSymbol = sym; lastTf = tf; return;
            }
            if (sym && lastSymbol && sym !== lastSymbol) { clearAll(); }
            if (tf && lastTf && tf !== lastTf) { clearAll(); }
            lastSymbol = sym || lastSymbol;
            lastTf = tf || lastTf;
        };

        // rd:click handler (from rotator.capture.js)
        const onClick = (evt) => {
            const d = evt.detail || {};
            ensureContext(d.symbol, d.tf);

            // LEFT button -> Alert then Target
            if (d.button === 'left') {
                if (!alertLine) {
                    alertLine = createLine(d.price, 'Alert', LineStyle.Solid);
                    log('Alert set at', d.price);
                    return;
                }
                if (!targetLine) {
                    targetLine = createLine(d.price, 'Target', LineStyle.Dashed);
                    log('Target set at', d.price);
                    return;
                }
                // If both already exist, replace the nearest (tiny UX: replace Target)
                removeLine(targetLine);
                targetLine = createLine(d.price, 'Target', LineStyle.Dashed);
                log('Target moved to', d.price);
                return;
            }

            // RIGHT button -> toggle Phantom
            if (d.button === 'right') {
                if (phantomLine) {
                    removeLine(phantomLine);
                    phantomLine = null;
                    log('Phantom removed');
                } else {
                    phantomLine = createLine(d.price, 'Phantom', LineStyle.Dotted);
                    log('Phantom set at', d.price);
                }
                return;
            }
        };

        // Optional external clear (future: when rotator emits a symbol/timeframe change)
        const onClear = () => clearAll();

        window.addEventListener('rd:click', onClick);
        window.addEventListener('rd:clear', onClear);

        // Cleanup
        window.addEventListener('beforeunload', () => {
            try { window.removeEventListener('rd:click', onClick); } catch { }
            try { window.removeEventListener('rd:clear', onClear); } catch { }
            clearAll();
            log('cleanup');
        });

        log('ready');
    } catch (err) {
        if (new URLSearchParams(location.search).get('debug') === '1') {
            console.error('[rd:ovl] init error', err);
        }
    }
})();
