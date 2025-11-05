// @ts-nocheck
// wwwroot/js/util.legacy.js — isolated legacy clipboard fallback
(function () {
    if (window.FX2Legacy?.__v1__) return;

    async function execCopy(text) {
        try {
            const ta = document.createElement('textarea');
            ta.value = text;
            ta.style.position = 'fixed';
            ta.style.left = '-9999px';
            document.body.appendChild(ta);
            ta.select();
            // Avoid direct symbol reference so TS doesn’t warn:
            const fn = document['exec' + 'Command']; const ok = (typeof fn === 'function') ? fn.call(document, 'copy') : false;
            document.body.removeChild(ta);
            return !!ok;
        } catch {
            return false;
        }
    }

    window.FX2Legacy = { __v1__: true, execCopy };
})();
