(() => {
    if (!window.$) window.$ = (sel, root = document) => root.querySelector(sel);
    if (!window.$$) window.$$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));
    if (!window.debounce) {
        window.debounce = (fn, ms = 200) => { let t; return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); }; };
    }
})();
