// Yönetim → Marka: tek logodan bütün simgeleri, telefon açılış görsellerini ve paylaşım görselini tarayıcıda üretir.
(() => {
    const form = document.getElementById("markaForm");
    if (!form) return;

    const $ = id => document.getElementById(id);
    const KOYU = "#10151c";
    let logo = null, logoTam = null, degisti = false;

    const yukle = src => new Promise((ok, hata) => { const i = new Image(); i.onload = () => ok(i); i.onerror = hata; i.src = src; });

    // Varsayılan logo: ana renk değiştirildiyse radar o rengin açık tonuna boyanır; yüklenmiş logo olduğu gibi kalır.
    // tam: kenarı düz, köşesiz hâli (telefonun kendi kestiği simgeler için)
    async function varsayilan(tam) {
        let svg = await (await fetch(form.dataset.varsayilanLogo)).text();
        const renk = $("Renk").value;
        if (renk.toLowerCase() !== form.dataset.varsayilanRenk.toLowerCase())
            svg = svg.replaceAll("#34d399", "#" + [1, 3, 5].map(i => Math.round(255 - (255 - parseInt(renk.slice(i, i + 2), 16)) * .62).toString(16).padStart(2, "0")).join(""));
        if (tam) svg = svg.replace(/<rect x=[^>]*>/, "").replace(' rx="15"', "");
        return yukle("data:image/svg+xml;base64," + btoa(svg.replace("<svg ", '<svg width="512" height="512" ')));
    }

    const kendiLogosu = () => degisti || form.dataset.yuklu === "1";

    function kare(ctx, x, y, n) {
        const oran = Math.min(n / logo.width, n / logo.height), w = logo.width * oran, h = logo.height * oran;
        if (degisti && $("logoZemin").checked) {
            ctx.fillStyle = $("Renk").value;
            ctx.beginPath(); ctx.roundRect(x, y, n, n, n * .225); ctx.fill();
            ctx.drawImage(logo, x + n * .16 + (n - w) * .34, y + n * .16 + (n - h) * .34, w * .68, h * .68);
        } else ctx.drawImage(logo, x + (n - w) / 2, y + (n - h) / 2, w, h);
    }

    function tuval(en, boy) { const c = document.createElement("canvas"); c.width = en; c.height = boy; return c; }

    function simge(c, bosluk, zemin) {
        const ctx = c.getContext("2d"), n = c.width;
        ctx.clearRect(0, 0, n, n);
        if (zemin) { ctx.fillStyle = zemin; ctx.fillRect(0, 0, n, n); }
        ctx.imageSmoothingQuality = "high";
        if (zemin && !kendiLogosu()) ctx.drawImage(logoTam, 0, 0, n, n);
        else kare(ctx, n * bosluk, n * bosluk, n * (1 - 2 * bosluk));
        return c;
    }

    const yazi = () => `"${$("YaziTipi").selectedOptions[0].text}", system-ui, sans-serif`;

    function sigdir(ctx, metin, kalin, boyut, en) {
        do ctx.font = `${kalin} ${boyut}px ${yazi()}`; while (ctx.measureText(metin).width > en && --boyut > 8);
        return boyut;
    }

    function acilis(c) {
        const ctx = c.getContext("2d"), w = c.width, h = c.height, b = Math.min(w, h) / 390;
        ctx.fillStyle = KOYU; ctx.fillRect(0, 0, w, h);
        ctx.imageSmoothingQuality = "high";
        const n = 112 * b, y = h * .42 - n * .75;
        kare(ctx, (w - n) / 2, y, n);
        ctx.textAlign = "center"; ctx.fillStyle = "#fff";
        sigdir(ctx, $("MarkaAdi").value, 700, 34 * b, w * .86); ctx.fillText($("MarkaAdi").value, w / 2, y + n + 56 * b);
        ctx.globalAlpha = .85;
        sigdir(ctx, $("Slogan").value, 500, 15 * b, w * .86); ctx.fillText($("Slogan").value, w / 2, y + n + 84 * b);
        ctx.font = `500 ${13 * b}px ${yazi()}`; ctx.fillText("Bir ÇevikPOS ürünüdür", w / 2, h - Math.max(56 * b, h * .065));
        ctx.globalAlpha = 1;
        return c;
    }

    function paylasim(c) {
        const ctx = c.getContext("2d"), w = 1200, h = 630, renk = $("Renk").value;
        ctx.fillStyle = KOYU; ctx.fillRect(0, 0, w, h);
        ctx.save(); ctx.strokeStyle = renk;
        for (let i = 1; i < 6; i++) { ctx.globalAlpha = .5 - i * .07; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(1010, 315, i * 92, 0, 7); ctx.stroke(); }
        ctx.fillStyle = renk;
        for (const [x, y, r] of [[935, 210, 11], [1085, 395, 14], [860, 400, 9], [1010, 120, 9], [1130, 230, 10]]) { ctx.globalAlpha = .25; ctx.beginPath(); ctx.arc(x, y, r * 2.4, 0, 7); ctx.fill(); ctx.globalAlpha = 1; ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill(); }
        ctx.restore();
        ctx.imageSmoothingQuality = "high";
        kare(ctx, 80, 150, 128);
        ctx.fillStyle = "#fff"; ctx.textAlign = "left";
        sigdir(ctx, $("MarkaAdi").value, 800, 92, 700); ctx.fillText($("MarkaAdi").value, 76, 385);
        ctx.globalAlpha = .85; sigdir(ctx, $("Slogan").value, 500, 38, 700); ctx.fillText($("Slogan").value, 80, 445);
        ctx.globalAlpha = .7; ctx.font = `500 24px ${yazi()}`; ctx.fillText("Bir ÇevikPOS ürünüdür", 80, 550);
        ctx.globalAlpha = 1;
        return c;
    }

    async function ciz() {
        if (!kendiLogosu()) { logo = await varsayilan(); logoTam = await varsayilan(true); }
        const ad = $("YaziTipi").selectedOptions[0].text;
        await Promise.all([500, 700, 800].map(k => document.fonts.load(`${k} 20px "${ad}"`, "Aığşİ"))).catch(() => { });
        acilis($("oTelefon")); simge($("oSimge"), .035, zeminRengi()); paylasim($("oPaylasim"));
        const o = tuval(192, 192); simge(o, 0); $("logoOnizle").src = o.toDataURL();
    }

    // iPhone saydam simgeyi siyah gösterir; yüklenen logonun arkasına zemin konur
    const zeminRengi = () => $("logoZemin").checked ? $("Renk").value : "#ffffff";

    const png = c => new Promise(ok => c.toBlob(ok, "image/png"));

    $("logoDosya").addEventListener("change", async e => {
        const d = e.target.files[0];
        if (!d) return;
        try { logo = await yukle(URL.createObjectURL(d)); degisti = true; $("markaDurum").textContent = logo.width < 256 ? "Bu görsel küçük; büyük ekranlarda bulanık görünebilir." : ""; await ciz(); }
        catch { $("markaDurum").textContent = "Bu dosya açılamadı. PNG, JPG ya da WebP seçin."; e.target.value = ""; }
    });
    for (const id of ["MarkaAdi", "Slogan", "Renk", "YaziTipi", "logoZemin"]) $(id).addEventListener("input", ciz);

    form.addEventListener("submit", async e => {
        e.preventDefault();
        const dugme = $("markaKaydet");
        dugme.disabled = true; $("markaDurum").textContent = "Görseller hazırlanıyor…";
        try {
            await ciz();
            const veri = new FormData(form);
            const ekle = async (ad, c) => veri.append("gorsel", await png(c), ad);
            const logo512 = simge(tuval(512, 512), 0);
            for (const n of [48, 192, 512]) await ekle(`firmaradar-${n}.png`, simge(tuval(n, n), 0));
            await ekle("firmaradar-maskable.png", simge(tuval(512, 512), .1, zeminRengi()));
            await ekle("firmaradar-apple.png", simge(tuval(180, 180), .035, zeminRengi()));
            await ekle("paylasim.png", paylasim(tuval(1200, 630)));
            for (const ad of window.acilisGorselleri) { const [, w, h] = ad.match(/(\d+)x(\d+)/); await ekle(ad, acilis(tuval(+w, +h))); }
            // Yalnızca kullanıcının kendi logosu "yüklü" sayılır; varsayılan logo renk değişince yeniden boyanır
            if (kendiLogosu()) await ekle("logo.png", logo512);
            $("markaDurum").textContent = "Kaydediliyor…";
            const y = await fetch(form.action, { method: "POST", body: veri, redirect: "manual" });
            // Yönlendirme elle izlenir; yoksa "kaydedildi" yazısı görünmeden kaybolur
            if (y.type !== "opaqueredirect") throw 0;
            location.reload();
        } catch { $("markaDurum").textContent = "Kaydedilemedi. Bağlantınızı kontrol edip yeniden deneyin."; dugme.disabled = false; }
    });

    (async () => { if (kendiLogosu()) logo = await yukle(form.dataset.logo); await ciz(); })();
})();
