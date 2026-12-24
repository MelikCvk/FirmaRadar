// Ana ekrana eklenen uygulama (PWA): açılış perdesi, servis çalışanı, "Uygulamayı yükle" düğmesi.
// <head> içinde, beklemeden yüklenir: perde sayfa çizilmeden önce açılmalı (satır içi betik kullanılmıyor).
(() => {
    "use strict";
    const html = document.documentElement;
    const kod = document.currentScript?.dataset.uygulama || ""; // çevrimdışı sayfasında boş
    const uygulamada = matchMedia("(display-mode: standalone)").matches || navigator.standalone === true;
    if (uygulamada) html.classList.add("uygulamada");

    // Açılış perdesi: uygulama her açıldığında bir kez, en az 1,5 sn (marka görünsün), en çok 2,6 sn
    let perde = false;
    try {
        perde = uygulamada && !sessionStorage.getItem("uygulama-acilis");
        if (perde) sessionStorage.setItem("uygulama-acilis", "1");
    } catch { /* gizli mod: perde yok */ }
    if (perde && kod) {
        html.classList.add("acilis-perdesi");
        const kaldir = () => {
            if (!html.classList.contains("acilis-perdesi") || html.classList.contains("acilis-bitiyor")) return;
            html.classList.add("acilis-bitiyor");
            setTimeout(() => html.classList.remove("acilis-perdesi", "acilis-bitiyor"), 320);
        };
        const sonra = (ms) => setTimeout(kaldir, Math.max(0, ms - performance.now()));
        if (document.readyState === "complete") sonra(1500);
        else addEventListener("load", () => sonra(1500), { once: true });
        sonra(2600);
    }

    if ("serviceWorker" in navigator && kod) {
        addEventListener("load", () => { navigator.serviceWorker.register("/sw.js").catch(() => {}); }, { once: true });
    }

    // Yükleme düğmesi: Android/masaüstü Chrome'da tarayıcının penceresi, iPhone/iPad'de kısa tarif
    let istek = null;
    const ios = /iP(hone|ad|od)/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
    const dugmeler = () => document.querySelectorAll("[data-uygulama-yukle]");
    const goster = (acik) => dugmeler().forEach((d) => { d.hidden = !acik; });
    addEventListener("beforeinstallprompt", (e) => { e.preventDefault(); istek = e; goster(true); });
    addEventListener("appinstalled", () => { istek = null; goster(false); });

    document.addEventListener("DOMContentLoaded", () => {
        if (!uygulamada && ios) goster(true);
        const ipucu = document.querySelector("[data-uygulama-ipucu]");
        document.addEventListener("click", async (e) => {
            const hedef = e.target instanceof Element ? e.target : null;
            if (hedef?.closest("[data-uygulama-yukle]")) {
                e.preventDefault();
                if (istek) {
                    istek.prompt();
                    const sonuc = await istek.userChoice.catch(() => null);
                    if (sonuc?.outcome === "accepted") { istek = null; goster(false); }
                } else if (ipucu) {
                    ipucu.hidden = false;
                }
            } else if (hedef?.closest("[data-uygulama-ipucu-kapat]") && ipucu) {
                ipucu.hidden = true;
            } else if (hedef?.closest("[data-yenile]")) {
                location.reload();
            }
        });
    });
})();
