window.kadroxCard3d = (function () {
    const bindings = new WeakMap();

    function clamp(v, min, max) {
        return Math.max(min, Math.min(max, v));
    }

    function attach(el) {
        if (!el || bindings.has(el)) return;

        let rafId = 0;
        let targetRx = 0;
        let targetRy = 0;
        let targetMx = 50;
        let targetMy = 50;
        let targetOp = 0;

        function apply() {
            rafId = 0;
            el.style.setProperty('--rx', targetRx.toFixed(2) + 'deg');
            el.style.setProperty('--ry', targetRy.toFixed(2) + 'deg');
            el.style.setProperty('--mx', targetMx.toFixed(1) + '%');
            el.style.setProperty('--my', targetMy.toFixed(1) + '%');
            el.style.setProperty('--glare-op', targetOp.toFixed(2));
        }

        function schedule() {
            if (!rafId) rafId = window.requestAnimationFrame(apply);
        }

        function onMove(ev) {
            const rect = el.getBoundingClientRect();
            if (!rect.width || !rect.height) return;
            const px = clamp((ev.clientX - rect.left) / rect.width, 0, 1);
            const py = clamp((ev.clientY - rect.top) / rect.height, 0, 1);
            targetRy = (px - 0.5) * 28;
            targetRx = (0.5 - py) * 24;
            targetMx = px * 100;
            targetMy = py * 100;
            targetOp = 0.95;
            el.classList.add('tilting');
            schedule();
        }

        function onReset() {
            targetRx = 0;
            targetRy = 0;
            targetMx = 50;
            targetMy = 50;
            targetOp = 0;
            el.classList.remove('tilting');
            schedule();
        }

        el.addEventListener('pointermove', onMove, { passive: true });
        el.addEventListener('pointerleave', onReset, { passive: true });
        el.addEventListener('pointercancel', onReset, { passive: true });

        bindings.set(el, {
            detach: function () {
                if (rafId) window.cancelAnimationFrame(rafId);
                el.removeEventListener('pointermove', onMove);
                el.removeEventListener('pointerleave', onReset);
                el.removeEventListener('pointercancel', onReset);
                el.classList.remove('tilting');
            }
        });
    }

    function detach(el) {
        const b = el ? bindings.get(el) : null;
        if (b) {
            b.detach();
            bindings.delete(el);
        }
    }

    return { attach: attach, detach: detach };
})();
