// overlay-save-toggle.js
// Adds a small "Save: ON/OFF" pill as an overlay inside the chart area.

(function () {
    const LS_KEY = 'fx2.saveEnabled';

    function readSaved() {
        try { return localStorage.getItem(LS_KEY) === 'true'; }
        catch { return false; }
    }

    function writeSaved(v) {
        try { localStorage.setItem(LS_KEY, String(!!v)); }
        catch { }
    }

    // Initialize flag if needed
    window.fx2 = window.fx2 || {};
    if (typeof window.fx2.enableSave !== 'boolean') {
        window.fx2.enableSave = readSaved();
    }

    function renderPill() {
        let pill = document.getElementById('fx2SaveOverlay');
        if (!pill) {
            pill = document.createElement('div');
            pill.id = 'fx2SaveOverlay';
            Object.assign(pill.style, {
                position: 'absolute',
                right: '10px',
                top: '10px',
                zIndex: 9999,
                padding: '6px 10px',
                borderRadius: '12px',
                font: '12px system-ui',
                cursor: 'pointer',
                userSelect: 'none',
                background: '#ffffffcc',
                color: '#000',
                border: '1px solid #ccc',
                boxShadow: '0 2px 6px rgba(0,0,0,.2)'
            });
            document.getElementById('chart').appendChild(pill);

            pill.addEventListener('click', function () {
                window.fx2.enableSave = !window.fx2.enableSave;
                writeSaved(window.fx2.enableSave);
                updateState();
            });
        }
        return pill;
    }

    function updateState() {
        const pill = renderPill();
        const on = !!window.fx2.enableSave;
        pill.textContent = on ? 'Save: ON' : 'Save: OFF';
        pill.style.background = on ? '#e8f5e9' : '#fff';
        pill.style.borderColor = on ? '#81c784' : '#ccc';
    }

    // Wait for chart element
    function init() {
        const chart = document.getElementById('chart');
        if (!chart) { setTimeout(init, 300); return; }
        renderPill();
        updateState();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
