(function () {
    const play = document.getElementById('play');
    const stop = document.getElementById('stop');
    const tfOrder = ['D', 'H4', 'H1', 'M30', 'M15', 'M5', 'M1'];
    const pressTF = (tf) => {
        const btn = [...document.querySelectorAll('.tf')].find(b => b.dataset.tf === tf);
        if (btn) btn.click();
    };

    window.addEventListener('keydown', (e) => {
        if (e.code === 'Space') { e.preventDefault(); (play.classList.contains('active') ? stop : play).click(); }
        if (e.code === 'ArrowRight') { e.preventDefault(); window.selectIndex && window.selectIndex((window.state?.index || 0) + 1); }
        if (e.code === 'ArrowLeft') { e.preventDefault(); window.selectIndex && window.selectIndex((window.state?.index || 0) - 1); }
        if (/Digit[1-7]/.test(e.code)) {
            const n = +e.code.replace('Digit', '') - 1;
            pressTF(tfOrder[n]);
        }
    });
})();
