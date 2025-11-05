// @ts-nocheck
// wwwroot/js/click-manager.js  (v24)
// Goal of v24: slim the file and delegate persistent lines + clear button to a separate module.
// - Still handles: 3-step entry (Alert → Target → Phantom), bubbles on LEFT, right-click LOCK, keyboard nudges.
// - On final save it calls PriceLines.init(...) IF that module is loaded. Otherwise it no-ops (no errors).
// - A tiny built-in "Clear" fallback remains so you can reset in-progress input even if PriceLines isn't present.
//   When price-lines.js is added, that module will own overlays and the Clear UX.

(function () {
    if (window.fx2Click && window.fx2Click.__v24__) return;

    // ---------- config ----------
    const CFG = {
        alertsUrl: (window.fx2Config && window.fx2Config.alertsUrl) || '/api/alerts',
        beepMs: 90,
        enableBeepDefault: true
    };

    const LS = {
        dir: 'fx2.dirChoice',       // 'auto' | 'Long' | 'Short'
        beep: 'fx2.beepEnabled'     // 'true' | 'false'
    };

    // ---------- module state ----------
    let _attached = false, _suspended = false;
    let _root = null;                 // #chart element
    let _symbol = 'AUD_CAD', _tf = 'M1', _precision = 5;

    // active overlay bits (during entry)
    let _active = null;               // { mode:'alert'|'target'|'phantom', y, price, x }
    let _line = null, _badge = null, _bubble = null, _shield = null, _rect = null;

    // tiny “fallback” clear button (only resets in-progress entry)
    let _fallbackClearBtn = null;

    // user prefs
    let _dirChoice = 'auto';
    let _beepEnabled = CFG.enableBeepDefault;

    // lock state: when true, mousemove won't change price
    let _locked = false;

    // stepper memory
    const _entry = {
        step: null,          // null | 'alert' | 'target' | 'phantom'
        alertPrice: null,
        targetPrice: null,
        phantomStop: null,
        direction: 'auto',
        reset() {
            this.step = null;
            this.alertPrice = null;
            this.targetPrice = null;
            this.phantomStop = null;
            this.direction = _dirChoice || 'auto';
            _locked = false;
        }
    };
    _entry.reset();

    try {
        _dirChoice = localStorage.getItem(LS.dir) || _dirChoice;
        const s = localStorage.getItem(LS.beep);
        if (s !== null) _beepEnabled = (s === 'true');
    } catch { }

    // ---------- utils ----------
    const Z = 2147483647;
    function clamp(v, lo, hi) { return Math.max(lo, Math.min(hi, v)); }
    function rect() { _rect = _root.getBoundingClientRect(); return _rect; }
    function fmt(n) { const k = Math.pow(10, _precision); return (Math.round(n * k) / k).toFixed(_precision); }
    function tick() { return Math.pow(10, -_precision); }

    function yToPrice(yClient) {
        if (!window.series || typeof window.series.coordinateToPrice !== 'function') return null;

        const r = rect(); const y = yClient - r.top;
        const p = window.series.coordinateToPrice(y);
        return (p == null || !isFinite(p)) ? null : Number(p);
    }
    function priceToY(p) {
        if (!window.series || typeof window.series.priceToCoordinate !== 'function') return null;
        const r = rect(); const y = window.series.priceToCoordinate(p);
        return y == null ? null : r.top + y;
    }

    // Toasts
    function ensureToastHost() {
        let host = document.getElementById('fx2ToastHost');
        if (!host) {
            host = document.createElement('div');
            host.id = 'fx2ToastHost';
            // a11y: live region for screen readers
            host.setAttribute('role', 'status');
            host.setAttribute('aria-live', 'polite');
            host.setAttribute('aria-atomic', 'true');
            Object.assign(host.style, {
                position: 'fixed', right: '14px', bottom: '14px', zIndex: String(Z),
                display: 'flex', flexDirection: 'column', gap: '8px', pointerEvents: 'none'
            });
            document.body.appendChild(host);
        }
        return host;
    }

    function toast(msg, kind) {
        const host = ensureToastHost();
        const t = document.createElement('div');
        Object.assign(t.style, {
            pointerEvents: 'auto',
            background: (kind === 'err') ? '#ffebee' : '#e8f5e9',
            border: '1px solid ' + ((kind === 'err') ? '#ffcdd2' : '#c8e6c9'),
            color: '#111', padding: '8px 10px', borderRadius: '8px',
            font: '13px system-ui', boxShadow: '0 8px 24px rgba(0,0,0,.18)'
        });
        t.setAttribute('role', 'status'); t.setAttribute('aria-live', 'polite'); t.setAttribute('aria-atomic', 'true');
        t.textContent = msg;
        host.appendChild(t);
        setTimeout(function () { t.style.opacity = '0'; t.style.transition = 'opacity .25s'; }, 2200);
        setTimeout(function () { if (t.parentNode) host.removeChild(t); }, 2500);
    }

    // Audio (simple)
    const Beep = (function () {
        let ctx = null, out = null, resumed = false;
        async function ensureCtx() {
            if (!ctx) {
                const A = window.AudioContext || window.webkitAudioContext;
                if (!A) return null;
                ctx = new A(); out = ctx.createGain(); out.connect(ctx.destination);
            }
            return ctx;
        }
        async function resumeOnGesture() {
            const c = await ensureCtx(); if (!c) return;
            if (c.state === 'suspended') { try { await c.resume(); } catch { } }
            resumed = true;
        }
        async function play(hz, ms, gain) {
            ms = (ms == null ? CFG.beepMs : ms);
            gain = (gain == null ? 0.12 : gain);
            const c = await ensureCtx(); if (!c || !resumed) return;
            if (c.state !== 'running') return;
            const o = c.createOscillator(); const g = c.createGain();
            o.type = 'sine'; o.frequency.value = hz;
            g.gain.setValueAtTime(gain, c.currentTime);
            g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + ms / 1000);
            o.connect(g).connect(out); o.start(); o.stop(c.currentTime + ms / 1000 + 0.02);
        }
        return { resumeOnGesture, play };
    })();

    // ---------- DOM for entry overlay ----------
    function ensureShield() {
        if (_shield) return _shield;
        _shield = document.createElement('div');
        _shield.className = 'fx2-input-shield';
        _root.appendChild(_shield);
        return _shield;
    }
    function ensureLine() {
        if (_line) return _line;
        _line = document.createElement('div');
        _line.className = 'fx2-preview-line';
        Object.assign(_line.style, { position: 'fixed', height: '1px', background: '#1a73e8', zIndex: String(Z - 2) });
        document.body.appendChild(_line);
        return _line;
    }
    function ensureBadge() {
        if (_badge) return _badge;
        _badge = document.createElement('div');
        _badge.className = 'fx2-price-badge';
        Object.assign(_badge.style, {
            position: 'fixed',
            padding: '2px 6px',
            font: '12px system-ui',
            color: '#1a73e8',
            background: '#fff',
            border: '1px solid #d0d7de',
            borderRadius: '6px',
            zIndex: String(Z - 1)
        });
        document.body.appendChild(_badge);
        return _badge;
    }
    function ensureBubble() {
        if (_bubble) return _bubble;
        _bubble = document.createElement('div');
        _bubble.className = 'fx2-confirm-bubble';
        Object.assign(_bubble.style, {
            position: 'fixed',
            background: '#fff',
            border: '1px solid #d0d7de',
            borderRadius: '10px',
            boxShadow: '0 8px 28px rgba(0,0,0,.25)',
            minWidth: '300px',
            zIndex: String(Z),
            pointerEvents: 'auto'
        });
        document.body.appendChild(_bubble);
        return _bubble;
    }

    function posLine(yClient) {
        if (!_line) return;
        const r = rect();
        const top = clamp(yClient, r.top, r.bottom);
        _line.style.top = top + 'px';
        _line.style.left = r.left + 'px';
        _line.style.right = (window.innerWidth - r.right) + 'px';
    }
    function posBadge(xClient, yClient) {
        if (!_badge) return;
        const r = rect();
        const bx = clamp(xClient + 8, r.left + 8, r.right - 8);
        const by = clamp(yClient - 18, r.top, r.bottom - 18);
        _badge.style.left = bx + 'px';
        _badge.style.top = by + 'px';
    }
    function posBadgeAtPrice() {
        if (!_badge || !_active) return;
        const r = rect();
        const y = priceToY(_active.price);
        if (y == null) return;
        const bx = clamp((r.left + r.right) / 2, r.left + 8, r.right - 8);
        const by = clamp(y - 18, r.top, r.bottom - 18);
        _badge.style.left = bx + 'px';
        _badge.style.top = by + 'px';
    }

    function clampBubbleIntoChart(bubbleEl) {
        if (!bubbleEl || !_root) return;
        const r = rect();
        const pad = 8;
        const w = bubbleEl.offsetWidth || 300;
        const h = bubbleEl.offsetHeight || 160;
        const curLeft = parseFloat(bubbleEl.style.left || '0');
        const curTop = parseFloat(bubbleEl.style.top || '0');
        const minLeft = r.left + pad;
        const maxLeft = r.right - pad - w;
        const minTop = r.top + pad;
        const maxTop = r.bottom - pad - h;
        const nextLeft = clamp(curLeft, minLeft, (maxLeft >= minLeft ? maxLeft : minLeft));
        const nextTop = clamp(curTop, minTop, (maxTop >= minTop ? maxTop : minTop));
        bubbleEl.style.left = nextLeft + 'px';
        bubbleEl.style.top = nextTop + 'px';
    }

    function hideAll() {
        if (_bubble) { _bubble.remove(); _bubble = null; }
        if (_line) { _line.remove(); _line = null; }
        if (_badge) { _badge.remove(); _badge = null; }
        if (_shield) { _shield.remove(); _shield = null; }
        _active = null; _entry.reset();
    }

    function parseLast() {
        const el = document.getElementById('statLast');
        const t = el ? el.textContent || '' : '';
        const m = t.match(/Last:\s*([0-9.]+)/i); return m ? Number(m[1]) : null;
    }

    async function postCamelJson(dto) {
        const res = await fetch(CFG.alertsUrl, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(dto)
        });
        const text = await res.text();
        if (!res.ok) {
            const err = new Error('HTTP ' + res.status + ': ' + text);
            err.status = res.status; err.body = text; throw err;
             }
        // Prefer JSON if available so we can show a detailed toast
            let data = null;
        const ct = (res.headers.get('content-type') || '').toLowerCase();
        if (ct.includes('application/json')) {
            data = JSON.parse(text);
            } else {
            try { data = JSON.parse(text); } catch { data = { raw: text }; }
            }
        return data;
    }

    function lockToggleUI() {
        if (!_bubble) return;
        const lockBtn = _bubble.querySelector('.fx2-lock');
        const priceEl = _bubble.querySelector('.fx2-bubble-price');
        if (lockBtn) lockBtn.textContent = _locked ? '🔒 Locked (Right-click to unlock)' : '🔓 Unlock (Right-click to lock)';
        if (priceEl) priceEl.style.color = _locked ? '#0b8043' : '#1a73e8';
        if (_locked) posBadgeAtPrice();
    }

    // ---------- PriceLines bridge ----------
    function hasPriceLines() {
        return !!(window.PriceLines && typeof window.PriceLines.init === 'function');
    }
    function plInit(payload) {
        try { if (hasPriceLines()) window.PriceLines.init(payload); } catch (e) { console.warn('PriceLines.init failed', e); }
    }
    function plClear() {
        try { if (hasPriceLines() && typeof window.PriceLines.clear === 'function') window.PriceLines.clear(); } catch (e) { console.warn('PriceLines.clear failed', e); }
    }

    // ---------- bubble rendering (DOM-built) ----------
    function makeBtn(text, cls) {
        const b = document.createElement('button');
        b.textContent = text;
        b.className = cls || '';
        Object.assign(b.style, {
            padding: '6px 10px',
            borderRadius: '8px',
            border: '1px solid #d0d7de',
            background: '#f6f8fa',
            cursor: 'pointer',
            font: '12px system-ui'
        });
        return b;
    }
    function hbox(gap = 8, wrap = true) {
        const d = document.createElement('div');
        Object.assign(d.style, {
            display: 'flex', gap: gap + 'px', alignItems: 'center',
            flexWrap: wrap ? 'wrap' : 'nowrap'
        });
        return d;
    }
    function vbox(pad = 10) {
        const d = document.createElement('div');
        Object.assign(d.style, { padding: pad + 'px' });
        return d;
    }

    function renderBubble(_xIgnored, yClient) {
        const b = ensureBubble();
        b.replaceChildren();

        const r = rect();
        b.style.left = (r.left + 10) + 'px';                       // left-anchored
        b.style.top = clamp(yClient + 12, r.top + 8, r.bottom - 8) + 'px';

        const root = vbox(10);
        const header = hbox(8, true);
        Object.assign(header.style, { justifyContent: 'space-between', marginBottom: '6px' });

        const leftHeader = hbox(8, false);
        const title = document.createElement('div');
        title.textContent =
            _entry.step === 'alert' ? 'Create Alert' :
                _entry.step === 'target' ? 'Set Target' :
                    _entry.step === 'phantom' ? 'Set Phantom Stop' : 'Select';
        Object.assign(title.style, { font: '600 14px system-ui', color: '#111' });
        leftHeader.appendChild(title);

        if (_entry.step === 'target' || _entry.step === 'phantom') {
            const backBtn = makeBtn('Back', 'fx2-back');
            leftHeader.appendChild(backBtn);
            backBtn.addEventListener('click', onBack);
        }

        const rightHeader = hbox(8, true);
        if (_entry.step === 'alert' || _entry.step === 'target' || _entry.step === 'phantom') {
            const lockBtn = makeBtn(_locked ? '🔒 Locked (Right-click to unlock)' : '🔓 Unlock (Right-click to lock)', 'fx2-lock');
            rightHeader.appendChild(lockBtn);
            lockBtn.addEventListener('click', toggleLock);
        }
        const soundBtn = makeBtn(_beepEnabled ? '🔊' : '🔇', 'fx2-sound');
        rightHeader.appendChild(soundBtn);
        soundBtn.addEventListener('click', function () {
            Beep.resumeOnGesture();
            _beepEnabled = !_beepEnabled;
            try { localStorage.setItem(LS.beep, String(_beepEnabled)); } catch { }
            soundBtn.textContent = _beepEnabled ? '🔊' : '🔇';
        });

        header.appendChild(leftHeader);
        header.appendChild(rightHeader);
        root.appendChild(header);

        const priceEl = document.createElement('div');
        priceEl.className = 'fx2-bubble-price';
        priceEl.textContent = _active ? fmt(_active.price) : '—';
        Object.assign(priceEl.style, { font: '700 16px system-ui', color: _locked ? '#0b8043' : '#1a73e8', marginBottom: '10px' });
        root.appendChild(priceEl);

        if (_entry.step === 'alert') {
            const dirRow = hbox(6, true);
            const lbl = document.createElement('span');
            lbl.textContent = 'Direction:'; Object.assign(lbl.style, { font: '12px system-ui', color: '#555' });
            dirRow.appendChild(lbl);
            ['auto', 'Long', 'Short'].forEach(function (d) {
                const pill = makeBtn(d, 'fx2-dir-pill'); Object.assign(pill.style, { borderRadius: '999px' });
                if (d === _entry.direction) { pill.style.background = '#e3f2fd'; pill.style.borderColor = '#90caf9'; }
                pill.addEventListener('click', function () {
                    Beep.resumeOnGesture();
                    _entry.direction = d; _dirChoice = d; try { localStorage.setItem(LS.dir, d); } catch { }
                    dirRow.querySelectorAll('.fx2-dir-pill').forEach(function (p) {
                        p.style.background = (p.textContent === d) ? '#e3f2fd' : '#f6f8fa';
                        p.style.borderColor = (p.textContent === d) ? '#90caf9' : '#d0d7de';
                    });
                });
                dirRow.appendChild(pill);
            });
            Object.assign(dirRow.style, { marginBottom: '10px' });
            root.appendChild(dirRow);
        } else {
            const drow = document.createElement('div');
            drow.innerHTML = 'Direction: <b>' + _entry.direction + '</b>';
            Object.assign(drow.style, { margin: '6px 0 10px 0', font: '12px system-ui', color: '#555' });
            root.appendChild(drow);
        }

        if (_entry.alertPrice != null || _entry.targetPrice != null || _entry.phantomStop != null) {
            const s = document.createElement('div');
            s.innerHTML =
                (_entry.alertPrice != null ? ('Alert: <b>' + fmt(_entry.alertPrice) + '</b>&nbsp;') : '') +
                (_entry.targetPrice != null ? ('Target: <b>' + fmt(_entry.targetPrice) + '</b>&nbsp;') : '') +
                (_entry.phantomStop != null ? ('Phantom: <b>' + fmt(_entry.phantomStop) + '</b>') : '');
            Object.assign(s.style, { font: '12px system-ui', color: '#666', margin: '4px 0 10px 0' });
            root.appendChild(s);
        }

        const actions = hbox(8, true);
        const confirmBtn = makeBtn('Confirm (Enter)', 'fx2-confirm');
        Object.assign(confirmBtn.style, { borderColor: '#90caf9', background: '#e3f2fd' });
        const cancelBtn = makeBtn('Cancel (Esc)', 'fx2-cancel');
        actions.appendChild(confirmBtn); actions.appendChild(cancelBtn);
        root.appendChild(actions);

        const tip = document.createElement('div');
        tip.innerHTML = 'Tip: move mouse to adjust price; <b>Right-click</b> to ' + (_locked ? 'unlock' : 'lock') + '; ↑/↓ to nudge; Shift+↑/↓ for larger step.';
        Object.assign(tip.style, { marginTop: '6px', color: '#888', font: '12px system-ui' });
        root.appendChild(tip);

        b.appendChild(root);
        clampBubbleIntoChart(b);

        confirmBtn.addEventListener('click', function () { Beep.resumeOnGesture(); onConfirm(); });
        cancelBtn.addEventListener('click', onCancel);
    }

    // ---------- flow ----------
    function begin(step, xClient, yClient) {
        const p = yToPrice(yClient); if (p == null) return;
        _active = { mode: step, y: yClient, x: xClient, price: p };

        if (step === 'target' && _entry.alertPrice == null) { toast('Pick alert first (left-click).', 'err'); return; }
        if (step === 'phantom' && (_entry.alertPrice == null || _entry.targetPrice == null)) { toast('Pick alert & target first.', 'err'); return; }

        if (_entry.step == null) _entry.step = step;

        _locked = false;
        ensureShield(); ensureLine(); ensureBadge();
        posLine(yClient); posBadge(xClient, yClient);
        renderBubble(xClient, yClient);
        updateBadge();
        lockToggleUI();
    }

    function updateBadge() {
        if (_badge && _active) _badge.textContent = fmt(_active.price);
    }

    function advanceStep() {
        if (_entry.step === 'alert') _entry.step = 'target';
        else if (_entry.step === 'target') _entry.step = 'phantom';
        else _entry.step = null;
        _locked = false;
        lockToggleUI();
    }

    function onBack() {
        if (_entry.step === 'target') { _entry.step = 'alert'; _entry.alertPrice = null; }
        else if (_entry.step === 'phantom') { _entry.step = 'target'; _entry.targetPrice = null; }
        _locked = false;
        if (_active) renderBubble(_active.x || rect().left + 20, _active.y || (rect().top + 40));
        lockToggleUI();
    }

    function onConfirm() {
        if (!_active) return;

        const price = Number(fmt(_active.price));

        // Step 1: set alert
        if (_entry.step === 'alert') {
            _entry.alertPrice = price;

            // If direction is 'auto', infer from last vs. alert
            if (_entry.direction === 'auto') {
                const last = parseLast();
                _entry.direction = (last == null || price >= last) ? 'Long' : 'Short';
            }

            advanceStep();                 // alert -> target
            _active.mode = 'target';
            renderBubble(_active.x || rect().left + 20, _active.y);
            return;
        }

        // Step 2: set target
        if (_entry.step === 'target') {
            _entry.targetPrice = price;
            advanceStep();                 // target -> phantom
            _active.mode = 'phantom';
            renderBubble(_active.x || rect().left + 20, _active.y);
            return;
        }

        // Step 3: set phantom (finalize)
        if (_entry.step === 'phantom') {
            _entry.phantomStop = price;

            const A = _entry.alertPrice;
            const T = _entry.targetPrice;
            const P = _entry.phantomStop;
            const D = _entry.direction;

            // Validate ordering
            const ok = (D === 'Long' && T > A && A > P) ||
                (D === 'Short' && T < A && A < P);
            if (!ok) {
                toast('Invalid ordering. For Long: target > alert > phantom. For Short: target < alert < phantom.', 'err');
                return;
            }

            // Build payload
            const dto = {
                symbol: _symbol,
                direction: _entry.direction,
                alertPrice: String(A),
                targetPrice: String(T),
                phantomStop: String(P)
            };

            // Feature flag for safety: default = preview only (no save)
            if (!(window.fx2 && window.fx2.enableSave === true)) {
                if (_beepEnabled) { Beep.play(_entry.direction === 'Long' ? 1000 : 700); }
                toast('Preview only (not saved). Enable with: window.fx2 = { enableSave:true }', 'ok');

                // Draw overlays without persisting
                plInit({
                    chartRootId: 'chart',
                    symbol: _symbol,
                    precision: _precision,
                    direction: _entry.direction,
                    values: { alert: A, target: T, phantom: P }
                });

                hideAll();
                return;
            }

            // Persist when enabled
            postCamelJson(dto).then(function () {
                if (_beepEnabled) { Beep.play(_entry.direction === 'Long' ? 1000 : 700); }
                // Build a concise confirmation using server-echoed values when present
                   var summary = 'Saved ✔️';
                   try {
                         if (resp && (resp.Symbol || (resp.Prices && (resp.Prices.Alert || resp.Prices.Target)))) {
                               var d = (resp.Direction === 1 || resp.Direction === 'Long') ? 'Long' :
                                           (resp.Direction === 2 || resp.Direction === 'Short') ? 'Short' : String(_entry.direction || '');
                               var pr = resp.Prices || {};
                               var aDisp = (pr.Alert && (pr.Alert.Display || pr.Alert.Raw)) ?? A;
                               var tDisp = (pr.Target && (pr.Target.Display || pr.Target.Raw)) ?? T;
                               var pDisp = (pr.Phantom && (pr.Phantom.Display || pr.Phantom.Raw)) ?? P;
                               summary = 'Saved ' + (resp.Symbol || _symbol) + ' (' + d + ')  A=' + aDisp + '  T=' + tDisp + '  P=' + pDisp;
                             }
                       } catch { /* keep default toast if anything unexpected */ }
                   toast(summary, 'ok');

                plInit({
                    chartRootId: 'chart',
                    symbol: _symbol,
                    precision: _precision,
                    direction: _entry.direction,
                    values: { alert: A, target: T, phantom: P }
                });
            }).catch(function (ex) {

                plInit({
                    chartRootId: 'chart',
                    symbol: _symbol,
                    precision: _precision,
                    direction: _entry.direction,
                    values: { alert: A, target: T, phantom: P }
                });
            }).catch(function (ex) {
                toast('Save failed ❌ ' + (ex && ex.body ? ex.body : ex.message || ex), 'err');
            }).finally(function () { hideAll(); });

            return;
        }
    }
    function onCancel() { hideAll(); }

    function toggleLock() { _locked = !_locked; lockToggleUI(); }

    // events
    function onMouseMove(e) {
        if (!_active || _suspended) return;

        if (_locked) {
            if (_line) {
                const y = priceToY(_active.price);
                if (y != null) posLine(y);
            }
            if (_badge) posBadgeAtPrice();
            return;
        }

        const p = yToPrice(e.clientY); if (p == null) return;
        _active.price = p; _active.x = e.clientX; _active.y = e.clientY;
        posLine(e.clientY); posBadge(e.clientX, e.clientY);
        if (_bubble) {
            const el = _bubble.querySelector('.fx2-bubble-price');
            if (el) el.textContent = fmt(p);
        }
    }

    function onMouseDown(e) {
        if (_suspended || !_attached || !_root) return;
        Beep.resumeOnGesture();

        // LEFT CLICK: manage entry steps; no auto-clear of external overlays (PriceLines has its own Clear)
        if (e.button === 0) {
            if (_entry.step === 'target' || _entry.step === 'phantom' || _entry.step === 'alert') {
                e.preventDefault();
                if (_active) {
                    _active.x = e.clientX; _active.y = e.clientY;
                    renderBubble(_active.x, _active.y);
                    lockToggleUI();
                }
                return;
            }
            e.preventDefault();
            hideAll(); _entry.reset(); _entry.step = 'alert';
            begin('alert', e.clientX, e.clientY);
            return;
        }

        // RIGHT CLICK: toggle LOCK if a step is active
        if (e.button === 2) {
            if (_entry.step === 'alert' || _entry.step === 'target' || _entry.step === 'phantom') {
                e.preventDefault();
                toggleLock();
                if (_active) {
                    _active.x = e.clientX; _active.y = e.clientY;
                    renderBubble(_active.x, _active.y);
                }
            }
        }
    }

    function onKeyDown(e) {
        if (!_active) return;

        if (e.key === 'Escape') { onCancel(); return; }
        if (e.key === 'Enter') { onConfirm(); return; }

        if (_entry.step === 'alert' || _entry.step === 'target' || _entry.step === 'phantom') {
            let d = 0;
            if (e.key === 'ArrowUp') d = +1;
            else if (e.key === 'ArrowDown') d = -1;
            if (d !== 0) {
                e.preventDefault();
                const step = e.shiftKey ? 10 : 1;
                const inc = d * step * tick();
                const next = Number(fmt((_active.price ?? 0) + inc));
                _active.price = next;
                const y = priceToY(next);
                if (y != null) {
                    posLine(y);
                    if (_locked) posBadgeAtPrice(); else posBadge(_active.x || rect().left + 8, y);
                    if (_bubble) {
                        const el = _bubble.querySelector('.fx2-bubble-price');
                        if (el) el.textContent = fmt(next);
                    }
                }
            }
            if (typeof e.key === 'string' && e.key.toLowerCase() === 'l') { e.preventDefault(); toggleLock(); }
        }
    }

    function onContextMenu(e) {
        if (!_root) return;
        if (e.target === _root || _root.contains(e.target) || (_bubble && _bubble.contains(e.target))) e.preventDefault();
    }

    function onScrollOrResize() {
        if (_active) {
            const y = priceToY(_active.price);
            if (y != null) posLine(y);
            if (_locked) posBadgeAtPrice();
            if (_bubble) clampBubbleIntoChart(_bubble);
        }
        // Keep fallback clear button aligned to chart bottom-left (only if external PriceLines not loaded)
        if (_fallbackClearBtn && !hasPriceLines()) {
            positionFallbackClear();
        }
    }

    // ---------- tiny fallback Clear (only resets in-progress entry) ----------
    function ensureFallbackClear() {
        if (hasPriceLines()) return; // external module will own the Clear UX
        if (_fallbackClearBtn) { positionFallbackClear(); return; }

        _fallbackClearBtn = document.createElement('button');
        _fallbackClearBtn.textContent = 'Clear';
        Object.assign(_fallbackClearBtn.style, {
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
        document.body.appendChild(_fallbackClearBtn);
        positionFallbackClear();

        _fallbackClearBtn.addEventListener('click', function (e) {
            e.preventDefault();
            const ok = window.confirm('Clear in-progress entry UI?');
            if (!ok) return;
            hideAll(); // only clears bubble/line/badge/lock; no persistent overlays here
            toast('Cleared current entry.', 'ok');
        });
    }
    function positionFallbackClear() {
        if (!_fallbackClearBtn || !_root) return;
        const r = rect();
        _fallbackClearBtn.style.left = (r.left + 10) + 'px';
        _fallbackClearBtn.style.top = (r.bottom - 38) + 'px';
    }
    function removeFallbackClear() {
        if (_fallbackClearBtn) { try { _fallbackClearBtn.remove(); } catch { } _fallbackClearBtn = null; }
    }

    // ---------- API ----------
    function attach(opts) {
        opts = opts || {};
        if (_attached) detach();
        _root = document.getElementById(opts.chartRootId || 'chart');
        if (!_root) throw new Error('fx2Click.attach: chart root not found');

        _symbol = opts.symbol || _symbol;
        _tf = opts.tf || _tf;
        _precision = (opts.precision != null ? opts.precision : _precision);

        _root.addEventListener('mousemove', onMouseMove, { capture: true });
        _root.addEventListener('mousedown', onMouseDown, { capture: true });
        window.addEventListener('keydown', onKeyDown);
        window.addEventListener('scroll', onScrollOrResize, { passive: true });
        window.addEventListener('resize', onScrollOrResize, { passive: true });
        window.addEventListener('contextmenu', onContextMenu);

        // If external price-lines module isn’t loaded yet, provide a tiny local Clear for convenience:
        ensureFallbackClear();

        // When symbol changes, external module (if present) should clear overlays; we simply forward the event by name.
        window.addEventListener('rotator:symbolChanged', function (evt) {
            try {
                const d = (evt && evt.detail) || {};
                _symbol = d.symbol || _symbol;
                // If you later want: window.PriceLines?.updateSymbol?.(_symbol);
            } catch { }
        });

        _attached = true;
    }

    function detach() {
        if (!_attached) return;
        try {
            _root.removeEventListener('mousemove', onMouseMove, { capture: true });
            _root.removeEventListener('mousedown', onMouseDown, { capture: true });
            window.removeEventListener('keydown', onKeyDown);
            window.removeEventListener('scroll', onScrollOrResize, { passive: true });
            window.removeEventListener('resize', onScrollOrResize, { passive: true });
            window.removeEventListener('contextmenu', onContextMenu);
        } catch { }
        hideAll();
        removeFallbackClear();
        _attached = false;
    }

    function suspend() { _suspended = true; hideAll(); }
    function resume() { _suspended = false; }
    function reset() { hideAll(); }

    function state() {
        return {
            symbol: _symbol, tf: _tf, precision: _precision,
            dirChoice: _dirChoice, beepEnabled: _beepEnabled,
            step: _entry.step, locked: _locked,
            alertPrice: _entry.alertPrice, targetPrice: _entry.targetPrice, phantomStop: _entry.phantomStop
        };
    }

    window.fx2Click = { attach, detach, suspend, resume, reset, state, __v24__: true };
})();
