window.kadroxPitch = (function () {
    const stateMap = new WeakMap();

    function storageKey(macId) {
        return 'kadrox_pitch_v1_' + macId;
    }

    function clamp(val, min, max) {
        return Math.max(min, Math.min(max, val));
    }

    function loadPositions(macId) {
        try {
            const raw = localStorage.getItem(storageKey(macId));
            if (!raw) return {};
            const parsed = JSON.parse(raw);
            return parsed && typeof parsed === 'object' ? parsed : {};
        } catch (_) {
            return {};
        }
    }

    function savePosition(macId, katilimId, x, y) {
        try {
            const map = loadPositions(macId);
            map[String(katilimId)] = { x: x, y: y };
            localStorage.setItem(storageKey(macId), JSON.stringify(map));
        } catch (_) { }
    }

    function clearPositions(macId) {
        try {
            localStorage.removeItem(storageKey(macId));
        } catch (_) { }
    }

    function attach(el, dotNetRef, macId) {
        if (!el) return;
        detach(el);

        let active = null;

        function onPointerDown(e) {
            if (el.dataset.editable !== 'true') return;
            const playerEl = e.target.closest('.kx-pitch-player[data-katilim-id]');
            if (!playerEl || !el.contains(playerEl)) return;

            e.preventDefault();

            const rect = el.getBoundingClientRect();
            const team = playerEl.dataset.team === 'B' ? 'B' : 'A';
            const katilimId = parseInt(playerEl.dataset.katilimId, 10);

            active = {
                pointerId: e.pointerId,
                playerEl: playerEl,
                rect: rect,
                team: team,
                katilimId: katilimId,
                x: parseFloat(playerEl.style.left) || 50,
                y: parseFloat(playerEl.style.top) || (team === 'A' ? 25 : 75)
            };

            playerEl.classList.add('dragging');
            try {
                playerEl.setPointerCapture(e.pointerId);
            } catch (_) { }
        }

        function onPointerMove(e) {
            if (!active || e.pointerId !== active.pointerId) return;
            e.preventDefault();

            const rect = active.rect;
            if (rect.width <= 0 || rect.height <= 0) return;

            const rawX = ((e.clientX - rect.left) / rect.width) * 100;
            const rawY = ((e.clientY - rect.top) / rect.height) * 100;

            const minY = active.team === 'A' ? 8 : 56;
            const maxY = active.team === 'A' ? 44 : 92;

            active.x = clamp(rawX, 9, 91);
            active.y = clamp(rawY, minY, maxY);

            active.playerEl.style.left = active.x.toFixed(1) + '%';
            active.playerEl.style.top = active.y.toFixed(1) + '%';
        }

        function finishDrag(e) {
            if (!active || (e && e.pointerId !== active.pointerId)) return;

            const current = active;
            active = null;

            current.playerEl.classList.remove('dragging');
            try {
                current.playerEl.releasePointerCapture(current.pointerId);
            } catch (_) { }

            const finalX = Math.round(current.x * 10) / 10;
            const finalY = Math.round(current.y * 10) / 10;

            if (!Number.isNaN(current.katilimId)) {
                savePosition(macId, current.katilimId, finalX, finalY);
                if (dotNetRef) {
                    dotNetRef.invokeMethodAsync('KonumGuncelleLocal', current.katilimId, finalX, finalY)
                        .catch(() => { });
                }
            }
        }

        el.addEventListener('pointerdown', onPointerDown, { passive: false });
        el.addEventListener('pointermove', onPointerMove, { passive: false });
        el.addEventListener('pointerup', finishDrag);
        el.addEventListener('pointercancel', finishDrag);

        stateMap.set(el, { onPointerDown, onPointerMove, finishDrag });
    }

    function detach(el) {
        if (!el) return;
        const handlers = stateMap.get(el);
        if (!handlers) return;

        el.removeEventListener('pointerdown', handlers.onPointerDown);
        el.removeEventListener('pointermove', handlers.onPointerMove);
        el.removeEventListener('pointerup', handlers.finishDrag);
        el.removeEventListener('pointercancel', handlers.finishDrag);
        stateMap.delete(el);
    }

    return { attach, detach, loadPositions, savePosition, clearPositions };
})();
