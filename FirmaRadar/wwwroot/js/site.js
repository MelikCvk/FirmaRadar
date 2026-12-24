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

// Mail metnine buton satırı ekler; adres kısmı seçili gelir, üzerine yazılır
document.addEventListener("click", e => {
    const d = e.target.closest("[data-buton-ekle]");
    if (!d) return;
    const m = document.querySelector(d.dataset.butonEkle), yer = m.selectionStart ?? m.value.length;
    const bas = m.value.slice(0, yer).trimEnd(), son = m.value.slice(yer).trimStart(), adres = "https://";
    const once = (bas ? bas + "\n\n" : "") + "Butonun yazısı: ";
    m.value = once + adres + (son ? "\n\n" + son : "");
    m.focus(); m.setSelectionRange(once.length - 16, once.length + adres.length);
    m.dispatchEvent(new Event("input", { bubbles: true }));
});
