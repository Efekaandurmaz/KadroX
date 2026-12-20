window.kadroxNav = (function () {
    const stateMap = new WeakMap();
    const MAX_TAB = 3;

    function clamp(val, min, max) {
        return Math.max(min, Math.min(max, val));
    }

    function attach(mainEl, navEl, dotNetRef, initialIndex, swipeEnabled) {
        if (!mainEl) return;
        detach(mainEl);

        const state = {
            tabIndex: typeof initialIndex === 'number' ? clamp(initialIndex, 0, MAX_TAB) : 0,
            swipeEnabled: !!swipeEnabled,
            navEl: navEl,
            dotNetRef: dotNetRef,
            startX: 0,
            startY: 0,
            lastX: 0,
            startTime: 0,
            mode: null,
            active: false
        };

        if (navEl) {
            navEl.style.setProperty('--kx-tab-index', String(state.tabIndex));
        }

        function getSlider() {
            return state.navEl ? state.navEl.querySelector('.kx-nav-slider') : null;
        }

        function resetVisuals(animateMain) {
            const slider = getSlider();
            if (slider) {
                slider.classList.remove('swiping');
                slider.style.transform = '';
            }
            if (animateMain) {
                mainEl.style.transition = 'transform 0.22s cubic-bezier(0.22, 1, 0.36, 1)';
                mainEl.style.transform = '';
                window.setTimeout(() => {
                    if (!state.active) {
                        mainEl.style.transition = '';
                    }
                }, 230);
            } else {
                mainEl.style.transition = '';
                mainEl.style.transform = '';
            }
        }

        function onTouchStart(e) {
            if (!state.swipeEnabled || !e.touches || e.touches.length !== 1) {
                state.active = false;
                return;
            }

            const target = e.target;
            if (target && target.closest && target.closest('.kx-pitch, .kx-pitch-wrap, [data-no-swipe], input, textarea, select, [contenteditable]')) {
                state.active = false;
                return;
            }

            const touch = e.touches[0];
            state.active = true;
            state.mode = null;
            state.startX = touch.clientX;
            state.startY = touch.clientY;
            state.lastX = touch.clientX;
            state.startTime = Date.now();
        }

        function onTouchMove(e) {
            if (!state.active || !e.touches || e.touches.length !== 1) return;

            const touch = e.touches[0];
            const rawDx = touch.clientX - state.startX;
            const rawDy = touch.clientY - state.startY;
            state.lastX = touch.clientX;

            if (!state.mode) {
                const dist = Math.hypot(rawDx, rawDy);
                if (dist < 12) return;
                if (Math.abs(rawDx) > Math.abs(rawDy) * 1.35) {
                    state.mode = 'h';
                } else {
                    state.mode = 'v';
                    return;
                }
            }

            if (state.mode !== 'h') return;

            let dx = rawDx;
            if ((state.tabIndex === 0 && dx > 0) || (state.tabIndex === MAX_TAB && dx < 0)) {
                dx = dx * 0.25;
            }

            const progress = clamp(dx / (window.innerWidth * 0.72), -1, 1);
            const targetPos = clamp(state.tabIndex - progress, -0.12, MAX_TAB + 0.12);

            const slider = getSlider();
            if (slider) {
                slider.classList.add('swiping');
                slider.style.transform = 'translate3d(' + (targetPos * 100).toFixed(2) + '%, 0, 0)';
            }

            mainEl.style.transition = 'none';
            mainEl.style.transform = 'translate3d(' + (dx * 0.18).toFixed(1) + 'px, 0, 0)';
        }

        function onTouchEnd() {
            if (!state.active) return;

            const mode = state.mode;
            const dx = state.lastX - state.startX;
            const dt = Date.now() - state.startTime;

            state.active = false;
            state.mode = null;

            resetVisuals(true);

            if (mode !== 'h') return;

            const passed = Math.abs(dx) > 62 || (Math.abs(dx) > 34 && dt < 240);
            if (!passed) return;

            let nextIndex = state.tabIndex;
            if (dx < 0 && state.tabIndex < MAX_TAB) {
                nextIndex = state.tabIndex + 1;
            } else if (dx > 0 && state.tabIndex > 0) {
                nextIndex = state.tabIndex - 1;
            }

            if (nextIndex !== state.tabIndex) {
                state.tabIndex = nextIndex;
                if (state.navEl) {
                    state.navEl.style.setProperty('--kx-tab-index', String(nextIndex));
                }
                if (state.dotNetRef) {
                    state.dotNetRef.invokeMethodAsync('SekmeyeGit', nextIndex).catch(() => { });
                }
            }
        }

        mainEl.addEventListener('touchstart', onTouchStart, { passive: true });
        mainEl.addEventListener('touchmove', onTouchMove, { passive: true });
        mainEl.addEventListener('touchend', onTouchEnd, { passive: true });
        mainEl.addEventListener('touchcancel', onTouchEnd, { passive: true });

        state.handlers = { onTouchStart, onTouchMove, onTouchEnd };
        stateMap.set(mainEl, state);
    }

    function syncTab(navEl, mainEl, newIndex, swipeEnabled, direction) {
        const clamped = typeof newIndex === 'number' ? clamp(newIndex, 0, MAX_TAB) : 0;

        if (navEl) {
            navEl.style.setProperty('--kx-tab-index', String(clamped));
        }

        if (mainEl) {
            const state = stateMap.get(mainEl);
            if (state) {
                state.tabIndex = clamped;
                state.swipeEnabled = !!swipeEnabled;
                state.navEl = navEl || state.navEl;
            }

            if (direction && direction !== 0) {
                mainEl.classList.remove('kx-glide-from-right', 'kx-glide-from-left');
                void mainEl.offsetWidth;
                mainEl.classList.add(direction > 0 ? 'kx-glide-from-right' : 'kx-glide-from-left');
            }
        }
    }

    function detach(mainEl) {
        if (!mainEl) return;
        const state = stateMap.get(mainEl);
        if (!state || !state.handlers) return;

        mainEl.removeEventListener('touchstart', state.handlers.onTouchStart);
        mainEl.removeEventListener('touchmove', state.handlers.onTouchMove);
        mainEl.removeEventListener('touchend', state.handlers.onTouchEnd);
        mainEl.removeEventListener('touchcancel', state.handlers.onTouchEnd);
        stateMap.delete(mainEl);
    }

    return { attach, syncTab, detach };
})();
