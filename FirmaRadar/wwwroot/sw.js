// Servis çalışanı: ana ekrana eklenen uygulamaların hızlı açılması ve bağlantı yokken düzgün bir sayfa.
// - Sayfaların kendisi (HTML) hiç önbelleğe alınmaz: her zaman güncel veri, oturum ve form anahtarı sunucudan gelir.
// - Stil, betik ve simgeler cihazda tutulur, arka planda tazelenir (bir sonraki açılış anında).
// - Bağlantı yoksa uygulama sayfaları yerine "İnternet bağlantısı yok" sayfası açılır.
const SURUM = "1";
const ONBELLEK = "uygulama-" + SURUM;
const CEVRIMDISI = "/uygulama/cevrimdisi.html";
const ONCEDEN = [CEVRIMDISI, "/uygulama/uygulama.css", "/uygulama/uygulama.js"];
// Önbelleğe alınabilecek dosyalar (yalnızca kendi alanımız)
const DOSYALAR = ["/css/", "/js/", "/uygulama/", "/fonts/", "/lib/", "/favicon.ico"];
// Bağlantı yokken çevrimdışı sayfasının gösterileceği uygulama sayfaları
const SAYFALAR = ["/panel", "/yonetim", "/firmalar", "/firma-ara", "/mail", "/sms", "/gonderimler", "/mail-sablonlari", "/sms-sablonlari", "/paketim", "/ayarlar", "/giris", "/kayit", "/sifremi-unuttum", "/sifre-degistir"];

self.addEventListener("install", (e) => {
    e.waitUntil(caches.open(ONBELLEK).then((c) => c.addAll(ONCEDEN)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (e) => {
    e.waitUntil((async () => {
        for (const ad of await caches.keys()) if (ad !== ONBELLEK) await caches.delete(ad);
        if (self.registration.navigationPreload) await self.registration.navigationPreload.enable();
        await self.clients.claim();
    })());
});

const altinda = (yol, liste) => liste.some((o) => o.endsWith("/") ? yol.startsWith(o) : (yol === o || yol.startsWith(o + "/")));

self.addEventListener("fetch", (e) => {
    const r = e.request;
    if (r.method !== "GET") return;
    const adres = new URL(r.url);
    if (adres.origin !== location.origin) return;

    if (r.mode === "navigate") {
        if (!altinda(adres.pathname, SAYFALAR)) return;
        e.respondWith((async () => {
            try {
                return (await e.preloadResponse) || await fetch(r);
            } catch {
                return (await caches.match(CEVRIMDISI)) || Response.error();
            }
        })());
        return;
    }

    if (!altinda(adres.pathname, DOSYALAR)) return;
    // Önce cihazdaki kopya (anında), aynı anda sunucudan tazele
    e.respondWith((async () => {
        const c = await caches.open(ONBELLEK);
        const eldeki = await c.match(r);
        const tazele = fetch(r).then(async (y) => {
            if (y.ok && y.type === "basic") {
                // Aynı dosyanın eski sürümlerini (?v=…) sil, önbellek şişmesin (sürümsüz kopyalar çevrimdışı sayfası için kalır)
                if (adres.search) {
                    for (const k of await c.keys()) {
                        const u = new URL(k.url);
                        if (u.pathname === adres.pathname && u.search && u.search !== adres.search) await c.delete(k);
                    }
                }
                await c.put(r, y.clone());
            }
            return y;
        });
        if (eldeki) {
            e.waitUntil(tazele.catch(() => {}));
            return eldeki;
        }
        return tazele;
    })());
});
