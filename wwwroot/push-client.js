window.kadroxPush = (function () {
    function urlBase64ToUint8Array(base64String) {
        const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
        const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
        const rawData = window.atob(base64);
        const outputArray = new Uint8Array(rawData.length);
        for (let i = 0; i < rawData.length; ++i) {
            outputArray[i] = rawData.charCodeAt(i);
        }
        return outputArray;
    }

    function arrayBufferToBase64Url(buffer) {
        const bytes = new Uint8Array(buffer);
        let binary = '';
        for (let i = 0; i < bytes.byteLength; i++) {
            binary += String.fromCharCode(bytes[i]);
        }
        return window.btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    }

    function detectIos() {
        const ua = navigator.userAgent || '';
        return /iPad|iPhone|iPod/.test(ua) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    }

    function detectStandalone() {
        return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
    }

    function isSupported() {
        return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
    }

    async function getRegistration() {
        let reg = await navigator.serviceWorker.getRegistration();
        if (!reg) {
            reg = await navigator.serviceWorker.register('/service-worker.js');
        }
        await navigator.serviceWorker.ready;
        return reg;
    }

    return {
        getStatus: async function () {
            const isIos = detectIos();
            const isStandalone = detectStandalone();
            const supported = isSupported();

            if (!supported) {
                return {
                    supported: false,
                    isIos: isIos,
                    isStandalone: isStandalone,
                    permission: 'unsupported',
                    subscribed: false,
                    endpoint: ''
                };
            }

            let subscribed = false;
            let endpoint = '';
            try {
                const reg = await navigator.serviceWorker.getRegistration();
                if (reg) {
                    const sub = await reg.pushManager.getSubscription();
                    if (sub) {
                        subscribed = true;
                        endpoint = sub.endpoint || '';
                    }
                }
            } catch (e) {
            }

            return {
                supported: true,
                isIos: isIos,
                isStandalone: isStandalone,
                permission: Notification.permission,
                subscribed: subscribed,
                endpoint: endpoint
            };
        },

        subscribe: async function (vapidPublicKey) {
            if (!isSupported()) {
                return { ok: false, error: 'Bu tarayıcı anlık bildirimleri desteklemiyor.' };
            }

            const permission = Notification.permission === 'granted'
                ? 'granted'
                : await Notification.requestPermission();

            if (permission !== 'granted') {
                return {
                    ok: false,
                    permission: permission,
                    error: permission === 'denied'
                        ? 'Bildirim izni engellendi. Tarayıcı ayarlarından KadroX için izin verebilirsin.'
                        : 'Bildirim izni verilmedi.'
                };
            }

            try {
                const reg = await getRegistration();
                const expectedKey = urlBase64ToUint8Array(vapidPublicKey);
                let sub = await reg.pushManager.getSubscription();

                if (sub) {
                    const existingKey = sub.options && sub.options.applicationServerKey
                        ? new Uint8Array(sub.options.applicationServerKey)
                        : null;
                    let keyMatches = false;
                    if (existingKey && existingKey.length === expectedKey.length) {
                        keyMatches = true;
                        for (let i = 0; i < existingKey.length; i++) {
                            if (existingKey[i] !== expectedKey[i]) {
                                keyMatches = false;
                                break;
                            }
                        }
                    }
                    if (!keyMatches) {
                        await sub.unsubscribe();
                        sub = null;
                    }
                }

                if (!sub) {
                    sub = await reg.pushManager.subscribe({
                        userVisibleOnly: true,
                        applicationServerKey: expectedKey
                    });
                }

                const p256dhBuf = sub.getKey('p256dh');
                const authBuf = sub.getKey('auth');
                if (!p256dhBuf || !authBuf) {
                    return { ok: false, error: 'Abonelik anahtarları alınamadı.' };
                }

                return {
                    ok: true,
                    permission: 'granted',
                    endpoint: sub.endpoint || '',
                    p256dh: arrayBufferToBase64Url(p256dhBuf),
                    auth: arrayBufferToBase64Url(authBuf)
                };
            } catch (err) {
                return { ok: false, error: (err && err.message) ? err.message : 'Bildirim aboneliği oluşturulamadı.' };
            }
        },

        unsubscribe: async function () {
            if (!isSupported()) {
                return { ok: true, endpoint: '' };
            }
            try {
                const reg = await navigator.serviceWorker.getRegistration();
                if (!reg) return { ok: true, endpoint: '' };
                const sub = await reg.pushManager.getSubscription();
                if (!sub) return { ok: true, endpoint: '' };
                const endpoint = sub.endpoint || '';
                await sub.unsubscribe();
                return { ok: true, endpoint: endpoint };
            } catch (err) {
                return { ok: false, error: (err && err.message) ? err.message : 'Abonelik iptal edilemedi.' };
            }
        }
    };
})();
