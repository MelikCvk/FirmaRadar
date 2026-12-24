// Telefonda tablo satırları kart olur; kartta görünecek sütun adları başlık satırından alınır
document.querySelectorAll(".fr-content table").forEach((tablo) => {
    const basliklar = [...tablo.querySelectorAll("thead th")].map((th) => th.textContent.trim());
    if (!basliklar.length) return;
    tablo.classList.add("fr-kartli");
    tablo.querySelectorAll("tbody tr").forEach((satir) => {
        const hucreler = [...satir.children];
        hucreler.forEach((td, i) => {
            td.dataset.etiket = basliklar[i] || "";
            const metin = td.textContent.trim();
            if (!td.querySelector("input, form, a, button") && (metin === "" || metin === "-" || metin === "/")) td.classList.add("fr-bos");
            if (td.querySelector("form, .btn")) td.classList.add("fr-tam");
        });
        hucreler.find((td) => td.dataset.etiket)?.classList.add("fr-ilk");
    });
});

// Alt sekmedeki "Menü"
const daha = document.getElementById("daha");
document.querySelectorAll("[data-daha-ac]").forEach((d) => d.addEventListener("click", () => daha.showModal()));
daha?.addEventListener("click", (e) => { if (e.target === daha || e.target.closest("[data-daha-kapat]")) daha.close(); });

// Havale bilgileri gibi alanlarda tek dokunuşla kopyalama
document.addEventListener("click", async e => {
    const d = e.target.closest("[data-kopyala]");
    if (!d) return;
    const eski = d.textContent;
    try { await navigator.clipboard.writeText(d.dataset.kopyala); d.textContent = "Kopyalandı"; }
    catch { d.textContent = "Kopyalanamadı"; }
    setTimeout(() => d.textContent = eski, 1600);
});
