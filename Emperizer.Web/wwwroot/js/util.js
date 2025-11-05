// wwwroot/js/util.js  (v1) — CSV helpers
(function () {
    if (window.FX2Util && window.FX2Util.__v1__) return;

    function csvEscape(s) {
        if (s == null) return '';
        s = String(s);
        return (/[",\n]/.test(s)) ? '"' + s.replace(/"/g, '""') + '"' : s;
    }

    function csvFromRows(rows) {
        // rows: Array<Array<string|number>>
        return rows.map(r => r.map(csvEscape).join(',')).join('\n');
    }

    function downloadCsv(fileName, rows) {
        const text = csvFromRows(rows);
        const blob = new Blob([text], { type: 'text/csv;charset=utf-8' });
        const a = document.createElement('a');
        a.href = URL.createObjectURL(blob);
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 0);
    }
    async function copyText(text) {
        try {
            if (navigator.clipboard?.writeText) {
                await navigator.clipboard.writeText(text);
                return true;
            }
        } catch { }
        // fallback moved to util.legacy.js to avoid TS warnings in this file
        try {
            if (window.FX2Legacy?.execCopy) {
                return !!(await window.FX2Legacy.execCopy(text));
            }
            return false;
        } catch { return false; }

    }

    // Simple debounce helper (waits for quiet time before running)
    function debounce(fn, delay) {
        let timer;
        return function (...args) {
            clearTimeout(timer);
            timer = setTimeout(() => fn.apply(this, args), delay);
        };
    }

    window.FX2Util = { __v1__: true, csvEscape, csvFromRows, downloadCsv, copyText, debounce };
})();

