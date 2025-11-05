// wwwroot/js/rotator.manualseed.js
// Lightweight helper to POST a manual alert to the Control Panel.
// Safe: loaded only when ?rotseed=1 is present on Rotator page.

(function () {
    async function postJSON(url, body) {
        const res = await fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(body)
        });
        const text = await res.text(); // don't assume JSON
        let payload = null;
        try { payload = JSON.parse(text); } catch { /* ignore */ }
        return { status: res.status, text, json: payload };
    }

    // Public helper you can call from Console:
    // window.seedManual({ symbol:'AUD_CAD', direction:'Long', alert:0.89563, target:0.90234, phantom:0.89210 })
    async function seedManual({ symbol, direction, alert, target, phantom }) {
        if (!symbol) throw new Error('symbol required');
        if (!direction) throw new Error('direction required');
        if (typeof alert !== 'number' || typeof target !== 'number' || typeof phantom !== 'number') {
            throw new Error('alert/target/phantom must be numbers');
        }

        const body = {
            symbol: symbol.toUpperCase(),
            direction: String(direction),     // accepts Long/Short/Buy/Sell/L/S
            alertPrice: alert,
            targetPrice: target,
            phantomStop: phantom
        };

        const result = await postJSON('/api/alerts/manual', body);
        console.log('[seedManual]', body, '→', result.status, result.json ?? result.text);
        if (result.status === 201 || result.status === 200) {
            toast('Manual alert saved for ' + body.symbol);
        } else {
            toast('Failed: ' + (result.json?.message ?? result.text));
        }
        return result;
    }

    // Optional: listen for a custom event if you want to fire from other scripts later
    // window.dispatchEvent(new CustomEvent('rotator:seed', { detail: {symbol, direction, alert, target, phantom} }))
    window.addEventListener('rotator:seed', (ev) => {
        const d = ev.detail || {};
        seedManual(d).catch(err => console.error(err));
    });

    // Tiny toast (no deps)
    function toast(msg) {
        try {
            let box = document.createElement('div');
            box.textContent = msg;
            box.style.position = 'fixed';
            box.style.right = '12px';
            box.style.bottom = '12px';
            box.style.padding = '10px 14px';
            box.style.background = 'rgba(0,0,0,0.8)';
            box.style.color = '#fff';
            box.style.borderRadius = '8px';
            box.style.font = '14px/1.2 system-ui, Arial, sans-serif';
            box.style.zIndex = 99999;
            document.body.appendChild(box);
            setTimeout(() => box.remove(), 2500);
        } catch { }
    }

    // export
    window.seedManual = seedManual;
})();
