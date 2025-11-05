// @ts-nocheck
// wwwroot/js/price-lines.js   (v2.2)
// v2.2:
//  - Emits an initial 'pricelines:updated' right after init if all three values exist.
//  - Adds getSnapshot() for external readers (router/debug).
//  - Keeps v2.1 watchdog, autosave, rollback, guardrails, precision, UI, etc.

(function () {
    if (window.PriceLines && window.PriceLines.__v22__) return;

    const Z = 2147483647;

    // -------- config --------
    const CFG = {
        alertsUrl: (window.fx2Config && window.fx2Config.alertsUrl) || '/api/alerts',
        enableAutosave: (window.fx2Config && window.fx2Config.enableLineAutosave === false) ? false : true,
        debounceMs: 700,
        toastOnSuccess: false
    };

    // -------- internal state --------
    let _root = null;
    let _symbol = '';
    let _precision = 5;
    let _direction = 'Long';
    let _vals = { alert: null, target: null, phantom: null };

    let _hAlert = null, _hTarget = null, _hPhantom = null;
    let _wrapAlert = null, _wrapTarget = null, _wrapPhantom = null;

    let _clearBtn = null;
    let _statusDot = null;
    let _status = 'idle';        // 'idle' | 'saving' | 'saved' | 'error'
    let _statusWatch = null;     // watchdog timer id

    let _dragging = null;
    let _focused = null;

    let _raf = null;

    // live-cross tracking
    let _lastClose = null;                                // previous candle close
    let _armed = { alert: true, target: true, phantom: true }; // debounce gate per key

    // autosave tracking
    let _saveTimer = null;
    let _saving = false;
    let _lastSaved = null;

    // -------- utils --------
    function clamp(v, lo, hi) { return Math.max(lo, Math.min(hi, v)); }
    function rect() { return _root.getBoundingClientRect(); }
    function tickSize() { return Math.pow(10, -_precision); }
    function fmt(n) { const k = Math.pow(10, _precision); return (Math.round(n * k) / k).toFixed(_precision); }

    function yToPriceAbs(yClient) {
        if (!window.series || typeof window.series.coordinateToPrice !== 'function') return null;
        const r = rect(); const yRel = yClient - r.top;
        const p = window.series.coordinateToPrice(yRel);
        return (p == null || !isFinite(p)) ? null : Number(p);
    }
    function priceToYAbs(price) {
        if (!window.series || typeof window.series.priceToCoordinate !== 'function') return null;
        const r = rect(); const yRel = window.series.priceToCoordinate(price);
        return yRel == null ? null : (r.top + yRel);
    }

    function toast(msg, kind) {
        let host = document.getElementById('fx2ToastHost');
        if (!host) {
            host = document.createElement('div');
            host.id = 'fx2ToastHost';
            Object.assign(host.style, {
                position: 'fixed', right: '14px', bottom: '14px', zIndex: String(Z),
                display: 'flex', flexDirection: 'column', gap: '8px', pointerEvents: 'none'
            });
            document.body.appendChild(host);
        }
        const t = document.createElement('div');
        Object.assign(t.style, {
            pointerEvents: 'auto',
            background: (kind === 'err') ? '#ffebee' : '#e8f5e9',
            border: '1px solid ' + ((kind === 'err') ? '#ffcdd2' : '#c8e6c9'),
            color: '#111', padding: '8px 10px', borderRadius: '8px',
            font: '13px system-ui', boxShadow: '0 8px 24px rgba(0,0,0,.18)'
        });
        t.textContent = msg;
        host.appendChild(t);
        setTimeout(function () { t.style.opacity = '0'; t.style.transition = 'opacity .25s'; }, 1800);
        setTimeout(function () { if (t.parentNode) host.removeChild(t); }, 2100);
    }

    function emit(name, detail) {
        try { window.dispatchEvent(new CustomEvent(name, { detail })); } catch (e) { console.warn('emit failed', e); }
    }

    // --- crossing + ping helpers ---
    function crossed(prev, curr, level) {
        if (prev == null || level == null) return false;
        prev = Number(prev); curr = Number(curr); level = Number(level);
        if (!isFinite(prev) || !isFinite(curr) || !isFinite(level)) return false;
        return (prev < level && curr >= level) || (prev > level && curr <= level);
    }

    function pingLabel(el, key) {
        if (!el) return;
        // quick pulse + outline flash
        el.style.transition = 'transform .12s ease, outline-color .12s ease, background-color .12s ease';
        el.style.transform = 'scale(1.06)';
        el.style.outline = '2px solid ' + (key === 'alert' ? '#90caf9' : key === 'target' ? '#a5d6a7' : '#ef9a9a');
        el.style.backgroundColor = '#fffbea';
        setTimeout(function () {
            el.style.transform = '';
            el.style.outline = '';
            el.style.backgroundColor = '';
        }, 220);
    }


    // -------- line factory --------
    function makeLine(colorHex, labelText, keyName) {
        const r = rect();
        const wrap = document.createElement('div');
        Object.assign(wrap.style, {
            position: 'fixed',
            left: r.left + 'px',
            right: (window.innerWidth - r.right) + 'px',
            top: r.top + 'px',
            height: r.height + 'px',
            zIndex: String(Z - 3),
            pointerEvents: 'none'
        });

        const line = document.createElement('div');
        Object.assign(line.style, { position: 'absolute', left: '0px', right: '0px', height: '1px', background: colorHex });

        const label = document.createElement('button');
        label.type = 'button';
        label.setAttribute('aria-label', labelText + ' line');
        label.textContent = labelText;
        Object.assign(label.style, {
            position: 'absolute',
            left: '6px',
            transform: 'translateY(-50%)',
            padding: '2px 6px',
            font: '11px system-ui',
            background: '#fff',
            border: '1px solid #d0d7de',
            borderRadius: '6px',
            color: '#111',
            pointerEvents: 'auto',
            boxShadow: '0 2px 8px rgba(0,0,0,.08)',
            cursor: 'grab'
        });

        label.addEventListener('mousedown', function (e) {
            e.preventDefault();
            _dragging = keyName;
            label.style.cursor = 'grabbing';
            _focused = keyName;
        });
        label.addEventListener('click', function () {
            _focused = keyName;
            label.style.outline = '2px solid #90caf9';
            setTimeout(function () { label.style.outline = ''; }, 150);
        });

        wrap.appendChild(line);
        wrap.appendChild(label);
        document.body.appendChild(wrap);

        function setYAbs(yAbs) {
            const r2 = rect();
            const yy = clamp(yAbs, r2.top, r2.bottom);
            const rel = yy - r2.top;
            line.style.top = rel + 'px';
            label.style.top = rel + 'px';
        }
        function syncSize() {
            const r2 = rect();
            wrap.style.left = r2.left + 'px';
            wrap.style.right = (window.innerWidth - r2.right) + 'px';
            wrap.style.top = r2.top + 'px';
            wrap.style.height = r2.height + 'px';
        }
        function setLivePriceText(p) { label.textContent = labelText + ' ' + fmt(p); }

        return { wrap, setYAbs, syncSize, setLivePriceText, label, remove: () => wrap.remove() };
    }

    // -------- ordering / precision --------
    function normalizeDirection() {
        if (_direction === 'auto') {
            if (_vals.alert != null && _vals.target != null && _vals.phantom != null) {
                _direction = (_vals.target > _vals.alert) ? 'Long' : 'Short';
            } else {
                _direction = 'Long';
            }
        }
        if (_direction !== 'Long' && _direction !== 'Short') _direction = 'Long';
    }
    function clampByOrdering(which, proposed) {
        normalizeDirection();
        const t = _vals.target, a = _vals.alert, p = _vals.phantom;
        let lo = -Infinity, hi = +Infinity;
        if (_direction === 'Long') {
            if (which === 'alert') { lo = (p != null ? p : -Infinity); hi = (t != null ? t : +Infinity); }
            if (which === 'target') { lo = (a != null ? a : -Infinity); hi = +Infinity; }
            if (which === 'phantom') { lo = -Infinity; hi = (a != null ? a : +Infinity); }
        } else {
            if (which === 'alert') { lo = (t != null ? t : -Infinity); hi = (p != null ? p : +Infinity); }
            if (which === 'target') { lo = -Infinity; hi = (a != null ? a : +Infinity); }
            if (which === 'phantom') { lo = (a != null ? a : -Infinity); hi = +Infinity; }
        }
        const clamped = clamp(proposed, lo, hi);
        const hitBound = (clamped !== proposed);
        return { value: clamped, hitBound };
    }
    function quantize(price) { const step = tickSize(); const q = Math.round(price / step) * step; return Number(fmt(q)); }

    // -------- Clear button + status dot --------
    function ensureClearButton() {
        if (_clearBtn) { positionClearButton(); return; }
        _clearBtn = document.createElement('button');
        _clearBtn.textContent = 'Clear';
        Object.assign(_clearBtn.style, {
            position: 'fixed',
            padding: '6px 10px',
            borderRadius: '8px',
            border: '1px solid #d0d7de',
            background: '#fff',
            cursor: 'pointer',
            font: '12px system-ui',
            zIndex: String(Z),
            boxShadow: '0 4px 14px rgba(0,0,0,.18)'
        });
        document.body.appendChild(_clearBtn);
        positionClearButton();
        _clearBtn.addEventListener('click', function (e) {
            e.preventDefault();
            const ok = window.confirm('Clear all overlays?');
            if (!ok) return;
            PriceLines.clear();
            emit('pricelines:cleared');
        });
    }
    function ensureStatusDot() {
        if (_statusDot) { positionStatusDot(); return; }
        _statusDot = document.createElement('div');
        _statusDot.title = 'Autosave status';
        Object.assign(_statusDot.style, {
            position: 'fixed',
            width: '10px', height: '10px',
            borderRadius: '50%',
            background: '#9aa0a6', // idle gray
            zIndex: String(Z),
            boxShadow: '0 0 0 1px #d0d7de, 0 0 8px rgba(0,0,0,.15)'
        });
        document.body.appendChild(_statusDot);
        positionStatusDot();
    }
    function setStatus(state) {
        _status = state;
        if (_statusWatch) { clearTimeout(_statusWatch); _statusWatch = null; }
        if (!_statusDot) return;

        const c = state === 'saving' ? '#1a73e8'
            : state === 'saved' ? '#0b8043'
                : state === 'error' ? '#c62828'
                    : '#9aa0a6'; // idle
        _statusDot.style.background = c;

        // Watchdog: if we sit in 'saving' too long, flip to 'saved'
        if (state === 'saving') {
            _statusWatch = setTimeout(function () {
                if (_status === 'saving') {
                    _status = 'saved';
                    _statusDot.style.background = '#0b8043';
                }
            }, 5000);
        }
    }
    function positionClearButton() {
        if (!_clearBtn || !_root) return;
        const r = rect();
        _clearBtn.style.left = (r.left + 10) + 'px';
        _clearBtn.style.top = (r.bottom - 38) + 'px';
    }
    function positionStatusDot() {
        if (!_statusDot || !_root) return;
        const r = rect();
        _statusDot.style.left = (r.left + 70) + 'px';
        _statusDot.style.top = (r.bottom - 30) + 'px';
    }

    // -------- main layout sync --------
    function onScrollOrResize() {
        [_hAlert, _hTarget, _hPhantom].forEach(function (h) { if (h) h.syncSize(); });
        positionClearButton(); positionStatusDot();
        if (_vals.alert != null && _hAlert) { const y = priceToYAbs(_vals.alert); if (y != null) _hAlert.setYAbs(y); }
        if (_vals.target != null && _hTarget) { const y = priceToYAbs(_vals.target); if (y != null) _hTarget.setYAbs(y); }
        if (_vals.phantom != null && _hPhantom) { const y = priceToYAbs(_vals.phantom); if (y != null) _hPhantom.setYAbs(y); }
    }
    function rafTick() { _raf = requestAnimationFrame(rafTick); }

    // -------- autosave --------
    function scheduleSave() {
        if (!CFG.enableAutosave) return;
        if (_saving) return;
        setStatus('saving');                 // show blue immediately
        if (_saveTimer) clearTimeout(_saveTimer);
        _saveTimer = setTimeout(doSave, CFG.debounceMs);
    }
    function currentSnapshot() {
        return {
            alert: Number(fmt(_vals.alert)),
            target: Number(fmt(_vals.target)),
            phantom: Number(fmt(_vals.phantom))
        };
    }
    async function doSave() {
        _saveTimer = null;
        if (!CFG.enableAutosave) { setStatus('idle'); return; }
        _saving = true;
        try {
            const snap = currentSnapshot();
            const payload = {
                symbol: _symbol,
                direction: _direction,
                alertPrice: String(snap.alert),
                targetPrice: String(snap.target),
                phantomStop: String(snap.phantom)
            };
            const res = await fetch(CFG.alertsUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'X-FX2-Edit': '1' },
                body: JSON.stringify(payload)
            });
            const text = await res.text();
            if (!res.ok) throw new Error('HTTP ' + res.status + ': ' + text);

            _lastSaved = snap;
            setStatus('saved');                // turn green on real success
            if (CFG.toastOnSuccess) toast('Saved edit ✔️', 'ok');
        } catch (err) {
            setStatus('error');                // red
            toast('Save failed — reverting. ' + (err && err.message ? err.message : err), 'err');
            if (_lastSaved) {
                _vals.alert = _lastSaved.alert;
                _vals.target = _lastSaved.target;
                _vals.phantom = _lastSaved.phantom;
                if (_hAlert) { const y = priceToYAbs(_vals.alert); if (y != null) _hAlert.setYAbs(y); _hAlert.setLivePriceText(_vals.alert); }
                if (_hTarget) { const y = priceToYAbs(_vals.target); if (y != null) _hTarget.setYAbs(y); _hTarget.setLivePriceText(_vals.target); }
                if (_hPhantom) { const y = priceToYAbs(_vals.phantom); if (y != null) _hPhantom.setYAbs(y); _hPhantom.setLivePriceText(_vals.phantom); }
                updateAndEmit('rollback');
            }
        } finally {
            _saving = false;
        }
    }

    // -------- drag & keys handlers --------
    function updateAndEmit(source) {
        normalizeDirection();
        emit('pricelines:updated', {
            symbol: _symbol,
            direction: _direction,
            alert: _vals.alert,
            target: _vals.target,
            phantom: _vals.phantom,
            source
        });
    }

    // --- new-candle evaluator ---
    function onNewCandle(ev) {
        var d = ev && ev.detail || {};
        if (!d || d.symbol !== _symbol) return;
        var curr = Number(d.close);
        if (!isFinite(curr)) return;

        var prev = _lastClose;
        // helper: check & ping once
        function check(key, level, labelEl) {
            if (level == null || !_armed[key]) return;
            if (crossed(prev, curr, Number(level))) {
                pingLabel(labelEl, key);
                emit('pricelines:cross', { symbol: _symbol, which: key, level: Number(level), price: curr, direction: _direction });
                _armed[key] = false;
                // re-arm shortly to avoid rapid repeats within same candle mass updates
                setTimeout(function () { _armed[key] = true; }, 600);
            }
        }

        if (prev != null) {
            check('alert', _vals.alert, _hAlert && _hAlert.label);
            check('target', _vals.target, _hTarget && _hTarget.label);
            check('phantom', _vals.phantom, _hPhantom && _hPhantom.label);
        }
        _lastClose = curr;
    }


    function onGlobalMouseMove(e) {
        if (!_dragging) return;
        const price = yToPriceAbs(e.clientY); if (price == null) return;
        const q = quantize(price);
        const { value, hitBound } = clampByOrdering(_dragging, q);
        if (hitBound) toast('Ordering limit reached', 'err');

        _vals[_dragging] = value;

        const yAbs = priceToYAbs(value);
        const h = (_dragging === 'alert') ? _hAlert : (_dragging === 'target') ? _hTarget : _hPhantom;
        if (h && yAbs != null) { h.setYAbs(yAbs); h.setLivePriceText(value); }

        if (_hAlert && _vals.alert != null) _hAlert.setLivePriceText(_vals.alert);
        if (_hTarget && _vals.target != null) _hTarget.setLivePriceText(_vals.target);
        if (_hPhantom && _vals.phantom != null) _hPhantom.setLivePriceText(_vals.phantom);
    }
    function onGlobalMouseUp() {
        if (!_dragging) return;
        const h = (_dragging === 'alert') ? _hAlert : (_dragging === 'target') ? _hTarget : _hPhantom;
        if (h) h.label.style.cursor = 'grab';
        _dragging = null;

        updateAndEmit('drag');
        scheduleSave();
    }

    function onGlobalKeyDown(e) {
        if (!_focused) return;
        if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;

        e.preventDefault();
        const d = (e.key === 'ArrowUp') ? +1 : -1;
        const step = (e.shiftKey ? 10 : 1) * tickSize();

        const current = _vals[_focused]; if (current == null) return;
        const next = quantize(current + d * step);
        const { value, hitBound } = clampByOrdering(_focused, next);
        if (hitBound) toast('Ordering limit reached', 'err');

        _vals[_focused] = value;

        const yAbs = priceToYAbs(value);
        const h = (_focused === 'alert') ? _hAlert : (_focused === 'target') ? _hTarget : _hPhantom;
        if (h && yAbs != null) { h.setYAbs(yAbs); h.setLivePriceText(value); }
        if (_hAlert && _vals.alert != null) _hAlert.setLivePriceText(_vals.alert);
        if (_hTarget && _vals.target != null) _hTarget.setLivePriceText(_vals.target);
        if (_hPhantom && _vals.phantom != null) _hPhantom.setLivePriceText(_vals.phantom);

        updateAndEmit('keys');
        scheduleSave();
    }

    // -------- public API --------
    const PriceLines = {
        init(opts) {
            try {
                if (!opts || !opts.chartRootId) throw new Error('Missing chartRootId');
                const root = document.getElementById(opts.chartRootId);
                if (!root) throw new Error('Chart root not found: ' + opts.chartRootId);

                _root = root;
                _symbol = opts.symbol || _symbol || '';
                _precision = (opts.precision != null ? opts.precision : _precision);
                _direction = opts.direction || _direction || 'Long';
                _vals = Object.assign({ alert: null, target: null, phantom: null }, opts.values || {});
                normalizeDirection();

                // Tear down previous
                PriceLines.clear();

                // Build lines
                _hAlert = makeLine('#1a73e8', 'Alert', 'alert');
                _hTarget = makeLine('#0b8043', 'Target', 'target');
                _hPhantom = makeLine('#c62828', 'Phantom', 'phantom');

                if (_vals.alert != null) { const y = priceToYAbs(_vals.alert); if (y != null) _hAlert.setYAbs(y); _hAlert.setLivePriceText(_vals.alert); }
                if (_vals.target != null) { const y = priceToYAbs(_vals.target); if (y != null) _hTarget.setYAbs(y); _hTarget.setLivePriceText(_vals.target); }
                if (_vals.phantom != null) { const y = priceToYAbs(_vals.phantom); if (y != null) _hPhantom.setYAbs(y); _hPhantom.setLivePriceText(_vals.phantom); }

                _wrapAlert = _hAlert.wrap; _wrapTarget = _hTarget.wrap; _wrapPhantom = _hPhantom.wrap;

                ensureClearButton(); ensureStatusDot(); setStatus('idle');

                // Save the initial snapshot as "last good"
                _lastSaved = _vals.alert != null && _vals.target != null && _vals.phantom != null
                    ? { alert: Number(fmt(_vals.alert)), target: Number(fmt(_vals.target)), phantom: Number(fmt(_vals.phantom)) }
                    : null;

                // listeners
                window.addEventListener('mousemove', onGlobalMouseMove, { capture: true });
                window.addEventListener('mouseup', onGlobalMouseUp, { capture: true });
                window.addEventListener('keydown', onGlobalKeyDown);
                window.addEventListener('scroll', onScrollOrResize, { passive: true });
                window.addEventListener('resize', onScrollOrResize, { passive: true });

                window.addEventListener('resize', onScrollOrResize, { passive: true });

                _raf = requestAnimationFrame(rafTick);
                onScrollOrResize();

                // NEW in v2.2: if all three values are present on init, emit once so routers can persist immediately
                if (_vals.alert != null && _vals.target != null && _vals.phantom != null) {
                    updateAndEmit('init');
                }
            } catch (e) {
                emit('pricelines:error', { message: String(e && e.message ? e.message : e) });
                console.error('PriceLines.init error', e);
            }
        },

        clear() {
            try {
                if (_raf) cancelAnimationFrame(_raf); _raf = null;
                window.removeEventListener('mousemove', onGlobalMouseMove, { capture: true });
                window.removeEventListener('mouseup', onGlobalMouseUp, { capture: true });
                window.removeEventListener('keydown', onGlobalKeyDown);
                window.removeEventListener('scroll', onScrollOrResize, { passive: true });
                window.removeEventListener('resize', onScrollOrResize, { passive: true });

                window.removeEventListener('rotator:newCandle', onNewCandle, { passive: true });
                _lastClose = null;
                _armed.alert = _armed.target = _armed.phantom = true;

                [_hAlert, _hTarget, _hPhantom].forEach(function (h) { if (h && h.remove) h.remove(); });
                _hAlert = _hTarget = _hPhantom = null;
                _wrapAlert = _wrapTarget = _wrapPhantom = null;

                if (_clearBtn) positionClearButton();
                if (_statusDot) positionStatusDot();

                _dragging = null;
                _focused = null;

                if (_saveTimer) { clearTimeout(_saveTimer); _saveTimer = null; }
                _saving = false;

                if (_statusWatch) { clearTimeout(_statusWatch); _statusWatch = null; }
                setStatus('idle');
            } catch (e) {
                console.warn('PriceLines.clear error', e);
            }
        },

        updateSymbol(sym) {
            _symbol = sym || _symbol;
            if (_clearBtn) positionClearButton();
            if (_statusDot) positionStatusDot();
        },

        // NEW: snapshot getter for debugging/routers (non-breaking)
        getSnapshot() {
            return {
                symbol: _symbol,
                direction: _direction,
                alert: _vals.alert,
                target: _vals.target,
                phantom: _vals.phantom,
                precision: _precision
            };
        },

        __v22__: true
    };

    window.PriceLines = PriceLines;
})();
