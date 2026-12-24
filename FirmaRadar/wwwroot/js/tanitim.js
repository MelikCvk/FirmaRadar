// Ana sayfa: örnek radar taraması ve ekran sekmeleri. Betik çalışmasa da başlık, düğmeler ve örnek liste görünür.
(() => {
    const kutu = document.getElementById("radar");
    const az = matchMedia("(prefers-reduced-motion: reduce)");

    if (kutu) {
        const tuval = kutu.querySelector("canvas"), ctx = tuval.getContext("2d");
        const liste = kutu.querySelector("[data-liste]"), say = kutu.querySelector("[data-say]");
        const dugmeler = [...kutu.querySelectorAll("[data-sektor]")];
        const stil = getComputedStyle(document.documentElement);
        const rgb = stil.getPropertyValue("--marka-rgb").trim() || "29,158,117", parlak = stil.getPropertyValue("--marka-parlak").trim() || "#7ec9b2";

        // [ad, telefon, e-posta, açı (0-1), uzaklık (0-1)]
        const ornek = [
            [["Örnek Diş Kliniği", "0216 000 00 01", "info@ornek.com", .06, .62], ["Numune Ağız ve Diş", "0216 000 00 02", "E-posta aranıyor", .24, .84], ["Deneme Polikliniği", "0216 000 00 03", "bilgi@deneme.com", .47, .5], ["Temsili Diş Merkezi", "0216 000 00 04", "Sitesi yok", .66, .78], ["Misal Ortodonti", "0216 000 00 05", "randevu@misal.com", .88, .42]],
            [["Örnek Kahve", "0212 000 00 11", "merhaba@ornek.com", .1, .45], ["Numune Kafe", "0212 000 00 12", "Sitesi yok", .2, .7], ["Deneme Kavurma", "0212 000 00 13", "siparis@deneme.com", .38, .88], ["Temsili Pastane", "0212 000 00 14", "E-posta aranıyor", .55, .4], ["Misal Fırın Kafe", "0212 000 00 15", "info@misal.com", .72, .66], ["Taslak Çay Evi", "0212 000 00 16", "Sitesi yok", .93, .8]],
            [["Örnek Oto Servis", "0312 000 00 21", "servis@ornek.com", .15, .8], ["Numune Lastik", "0312 000 00 22", "Sitesi yok", .42, .6], ["Deneme Oto Elektrik", "0312 000 00 23", "bilgi@deneme.com", .63, .86], ["Temsili Kaporta", "0312 000 00 24", "E-posta aranıyor", .85, .55]],
            [["Örnek Kuaför", "0232 000 00 31", "info@ornek.com", .04, .5], ["Numune Güzellik", "0232 000 00 32", "randevu@numune.com", .3, .66], ["Deneme Saç Tasarım", "0232 000 00 33", "Sitesi yok", .52, .82], ["Temsili Berber", "0232 000 00 34", "E-posta aranıyor", .7, .45], ["Misal Stüdyo", "0232 000 00 35", "merhaba@misal.com", .9, .74]]
        ];

        let harita = null, en = 0, boy = 0, mx = 0, my = 0, r = 0, oran = 1, secili = 0, baslangic = 0, kare = 0, gorunen = 0;

        // Hayali bir kıyı kenti: mahalleler farklı açılarda sokaklardan oluşur; aynı tohum hep aynı haritayı verir
        function haritaCiz() {
            harita = document.createElement("canvas"); harita.width = tuval.width; harita.height = tuval.height;
            const c = harita.getContext("2d"); c.scale(oran, oran);
            let t = 7; const rast = () => (t = (t * 16807) % 2147483647) / 2147483647;
            c.fillStyle = "#151c25"; c.fillRect(0, 0, en, boy);
            const adim = Math.max(26, r / 9);
            for (const [x, y, w, h, a] of [[-.1, -.1, .62, .7, -.22], [.42, -.15, .75, .62, .3], [-.15, .48, .7, .7, .14], [.45, .4, .75, .8, -.4]]) {
                c.save(); c.beginPath(); c.rect(x * en, y * boy, w * en, h * boy); c.clip();
                c.translate((x + w / 2) * en, (y + h / 2) * boy); c.rotate(a);
                const u = Math.hypot(en, boy);
                for (let i = -u; i < u; i += adim) for (let j = -u; j < u; j += adim * 1.5) {
                    if (rast() < .1) { c.fillStyle = "#18271f"; c.fillRect(i + 2, j + 2, adim - 4, adim * 1.5 - 4); continue; }
                    c.fillStyle = rast() < .5 ? "#1c2530" : "#1f2935";
                    c.fillRect(i + 2, j + 2, adim - 4, (adim * 1.5 - 6) * .5); c.fillRect(i + 2, j + 2 + adim * .76, adim - 4, (adim * 1.5 - 6) * .5);
                }
                c.restore();
            }
            c.lineCap = "round"; c.lineJoin = "round";
            const yol = (k, renk, n) => { c.strokeStyle = renk; c.lineWidth = k; c.beginPath(); n.forEach(([x, y], i) => i ? c.lineTo(x * en, y * boy) : c.moveTo(x * en, y * boy)); c.stroke(); };
            const caddeler = [[[-.05, .3], [.3, .36], [.55, .3], [1.05, .1]], [[.3, -.05], [.36, .4], [.5, .62], [.52, 1.05]], [[.36, .4], [.7, .56], [1.05, .52]], [[-.05, .8], [.26, .7], [.5, .62]]];
            for (const n of caddeler) yol(9, "#10151c", n);
            for (const n of caddeler) yol(5, "#334151", n);
            c.fillStyle = "#0c1a24"; c.beginPath(); c.moveTo(en * .8, boy * 1.02);
            c.bezierCurveTo(en * .74, boy * .86, en * .9, boy * .8, en * .88, boy * .66); c.bezierCurveTo(en * .87, boy * .56, en * .97, boy * .52, en * 1.02, boy * .4);
            c.lineTo(en * 1.02, boy * 1.02); c.fill();
        }

        function olc() {
            const k = tuval.getBoundingClientRect();
            if (!k.width || (Math.round(k.width) === Math.round(en) && Math.round(k.height) === Math.round(boy))) return;
            oran = Math.min(2, devicePixelRatio || 1); en = k.width; boy = k.height;
            tuval.width = en * oran; tuval.height = boy * oran;
            const genis = matchMedia("(min-width: 1001px)").matches;
            // Geniş ekranda üstte düğmeler, altta sonuç kartı var; noktalar ikisinin arasında kalır
            const alt = boy - 262;
            mx = en * (genis ? .56 : .5); my = genis ? (68 + alt) / 2 : boy * .5; r = genis ? Math.min(en * .43, (alt - 68) / 1.6) : Math.min(en * .46, boy * .42);
            haritaCiz(); ciz(kare ? undefined : 1);
        }

        function ciz(p) {
            if (p === undefined) return;
            ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.drawImage(harita, 0, 0); ctx.scale(oran, oran);
            ctx.strokeStyle = `rgba(${rgb},.55)`; ctx.lineWidth = 1.2;
            for (let i = 1; i <= 4; i++) { ctx.beginPath(); ctx.arc(mx, my, r * i / 4, 0, 7); ctx.stroke(); }
            const bas = -Math.PI / 2, aci = bas + p * Math.PI * 2;
            if (p < 1) {
                const g = ctx.createConicGradient(aci - 1.1, mx, my);
                g.addColorStop(0, `rgba(${rgb},0)`); g.addColorStop(1.1 / (Math.PI * 2), `rgba(${rgb},.6)`); g.addColorStop(1.1 / (Math.PI * 2) + .0001, `rgba(${rgb},0)`);
                ctx.fillStyle = g; ctx.beginPath(); ctx.arc(mx, my, r, 0, 7); ctx.fill();
                ctx.strokeStyle = parlak; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(mx, my); ctx.lineTo(mx + Math.cos(aci) * r, my + Math.sin(aci) * r); ctx.stroke();
            } else { ctx.fillStyle = `rgba(${rgb},.1)`; ctx.beginPath(); ctx.arc(mx, my, r, 0, 7); ctx.fill(); }
            ctx.fillStyle = "#fff"; ctx.beginPath(); ctx.arc(mx, my, 4, 0, 7); ctx.fill();
            for (const f of ornek[secili]) {
                const gecen = p - f[3]; if (gecen < 0) continue;
                const b = Math.min(1, gecen / .06), a = bas + f[3] * Math.PI * 2, x = mx + Math.cos(a) * r * f[4], y = my + Math.sin(a) * r * f[4];
                ctx.fillStyle = `rgba(${rgb},.3)`; ctx.beginPath(); ctx.arc(x, y, 16 * b + (1 - b) * 26, 0, 7); ctx.fill();
                ctx.fillStyle = "#fff"; ctx.beginPath(); ctx.arc(x, y, 7.5 * b, 0, 7); ctx.fill();
                ctx.fillStyle = `rgb(${rgb})`; ctx.beginPath(); ctx.arc(x, y, 5 * b, 0, 7); ctx.fill();
            }
        }

        function ekle(f) {
            const li = document.createElement("li"), b = document.createElement("b"), s = document.createElement("span"), i = document.createElement("i");
            b.textContent = f[0]; s.textContent = f[1]; i.textContent = f[2]; li.append(b, s, i); li.className = "yeni";
            liste.prepend(li); while (liste.children.length > 3) liste.lastChild.remove();
            say.textContent = ++gorunen;
        }

        function adim(z) {
            const p = Math.min(1, (z - baslangic) / 2600);
            while (gorunen < ornek[secili].length && ornek[secili][gorunen][3] <= p) ekle(ornek[secili][gorunen]);
            ciz(p); kare = p < 1 ? requestAnimationFrame(adim) : 0; // tarama bitince çizim durur, pil harcamaz
        }

        function tara(n) {
            cancelAnimationFrame(kare); kare = 0; secili = n; gorunen = 0; liste.replaceChildren();
            dugmeler.forEach((d, i) => d.setAttribute("aria-pressed", i === n));
            if (az.matches) { ornek[n].forEach(ekle); ciz(1); return; }
            say.textContent = 0; baslangic = performance.now(); kare = requestAnimationFrame(adim);
        }

        dugmeler.forEach((d, i) => d.addEventListener("click", () => tara(i)));
        new ResizeObserver(olc).observe(tuval);
        olc(); tara(0);
    }

    const sekmeler = [...document.querySelectorAll(".ekran-secim [role=tab]")];
    const sec = n => sekmeler.forEach((s, i) => {
        s.setAttribute("aria-selected", i === n); s.tabIndex = i === n ? 0 : -1;
        document.getElementById(s.getAttribute("aria-controls")).hidden = i !== n;
    });
    sekmeler.forEach((s, i) => {
        s.addEventListener("click", () => sec(i));
        s.addEventListener("keydown", e => {
            const yon = { ArrowRight: 1, ArrowLeft: -1 }[e.key]; if (!yon) return;
            const n = (i + yon + sekmeler.length) % sekmeler.length; sec(n); sekmeler[n].focus();
        });
    });
})();
