// Kampanya duyurusu. Sıra: önce pencere / köşe kartı; kapatılıp sayfa kaydırılınca üst bant (şerit ya da kayan yazı).
// Üst bandı kapatan bu kampanya sürümünü o tarayıcıda bir daha görmez. Yönetici kaydettikçe sürüm değişir, yeniden görünür.
(() => {
    const kutular = [...document.querySelectorAll("[data-kmp]")];
    if (!kutular.length) return;
    const surum = kutular[0].dataset.surum;
    const BITTI = "firmaradar-kampanya-" + surum, ILK = "firmaradar-kampanya-" + surum + "-ilk";
    const onizleme = new URLSearchParams(location.search).has("kampanya-onizle");
    const oku = (a) => { try { return !onizleme && localStorage.getItem(a) === "1"; } catch { return false; } };
    const yaz = (a) => { try { localStorage.setItem(a, "1"); } catch { } };
    if (oku(BITTI)) return;

    const ilkler = kutular.filter((k) => k.dataset.asama === "ilk");
    const bant = kutular.find((k) => k.dataset.asama === "bant");

    const goster = (k) => {
        k.hidden = false;
        requestAnimationFrame(() => k.classList.add("acik"));
        if (k === bant) document.body.classList.add("kmp-bantli");
        if (k.dataset.bicim === "pencere") k.querySelector(".kmp-kart")?.focus({ preventScroll: true });
    };
    const gizle = (k) => {
        k.classList.remove("acik");
        if (k === bant) document.body.classList.remove("kmp-bantli");
        setTimeout(() => { k.hidden = true; }, 250);
    };
    // Üst bant: kaydırmaya başlayınca (sayfayı gezerken) görünür
    const bantiKaydirinca = () => {
        if (!bant) { yaz(BITTI); return; }
        const bak = () => { if (window.scrollY > 60) { window.removeEventListener("scroll", bak); goster(bant); } };
        window.addEventListener("scroll", bak, { passive: true });
        bak();
    };

    // Pencere ve köşe kartı birlikteyse sırayla: önce pencere, kapatınca köşe kartı
    const sira = ["pencere", "kose"].map((b) => ilkler.find((k) => k.dataset.bicim === b)).filter(Boolean);
    const ilkKapandi = (k) => {
        gizle(k);
        const sonraki = sira[sira.indexOf(k) + 1];
        if (sonraki) { setTimeout(() => goster(sonraki), 600); return; }
        yaz(ILK);
        bantiKaydirinca();
    };

    if (sira.length && !oku(ILK)) {
        setTimeout(() => goster(sira[0]), onizleme ? 50 : sira[0].dataset.bicim === "pencere" ? 2500 : 1500);
    } else if (bant) {
        setTimeout(() => goster(bant), onizleme ? 50 : 300);
    }

    kutular.forEach((k) => {
        const kapat = () => {
            if (k.hidden) return;
            if (k === bant) { gizle(k); yaz(BITTI); } // üstten kapatan bir daha görmez
            else ilkKapandi(k);
        };
        k.querySelectorAll("[data-kmp-kapat]").forEach((d) => d.addEventListener("click", kapat));
        if (k.dataset.bicim === "pencere") {
            k.addEventListener("click", (e) => { if (e.target === k) kapat(); });
            document.addEventListener("keydown", (e) => { if (e.key === "Escape" && !k.hidden) kapat(); });
        }
        k.querySelectorAll("[data-kmp-kopyala]").forEach((d) => d.addEventListener("click", async () => {
            const kod = d.dataset.kmpKopyala;
            let tamam = false;
            try { await navigator.clipboard.writeText(kod); tamam = true; } catch {
                const g = document.createElement("textarea");
                g.value = kod; g.setAttribute("readonly", ""); g.className = "visually-hidden";
                document.body.appendChild(g); g.select();
                try { tamam = document.execCommand("copy"); } catch { }
                g.remove();
            }
            const em = d.querySelector("em");
            if (em) { const eski = em.dataset.eski ??= em.textContent; em.textContent = tamam ? "Kopyalandı ✓" : "Kodu seçin"; setTimeout(() => { em.textContent = eski; }, 2200); }
            d.classList.toggle("kopyalandi", tamam);
        }));
    });
})();
