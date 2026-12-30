// Siteyi gerçek tarayıcıda baştan sona dener: kurulum, ayarlar, marka, üyelik, arama, kayıt, çöp kutusu, havale, toplu mail
// ve bütün ekranlar beş boyutta. Google yerine örnek firma veren yerel bir sunucu kullanır; dışarı hiçbir istek gitmez.
//   dotnet publish FirmaRadar -c Release -o /tmp/gez/site && node araclar/gez/gez.js /tmp/gez
// Gerekenler: playwright, openssl, python3. Ekran görüntüleri /tmp/gez/shot içine yazılır. Sorun varsa çıkış kodu 1 olur.
const { chromium } = require("playwright"), fs = require("fs"), https = require("https"), http = require("http"), net = require("net"), path = require("path");
const { spawn, execFileSync } = require("child_process");

const kok = path.resolve(process.argv[2] || "/tmp/gez"), veri = kok + "/veri", shot = kok + "/shot", PORT = 5099, B = `http://127.0.0.1:${PORT}`;
const SIFRE = "Guclu-Sifre-1", BOYUTLAR = { se: [320, 568], cep: [390, 844], buyuk: [430, 932], tablet: [820, 1180], masa: [1366, 850] };
const sorunlar = [], sorun = (...x) => { sorunlar.push(x.join(" ")); console.log("SORUN", ...x); };
const bekle = (ad, sart) => sart ? console.log("tamam", ad) : sorun(ad);

for (const k of [veri, shot]) { fs.rmSync(k, { recursive: true, force: true }); fs.mkdirSync(k, { recursive: true }); }
execFileSync("python3", [path.join(__dirname, "../../.github/scripts/firma-verisi.py"), "--ornek", veri + "/firma-verisi-ornek.db"]);

const adlar = ["Örnek Diş Kliniği", "Numune Ağız ve Diş", "Deneme Polikliniği", "Temsili Diş Merkezi", "Misal Ortodonti", "Taslak Gülüş Kliniği", "Örnek Çocuk Diş", "Numune İmplant Merkezi", "Deneme Diş Estetik", "Temsili Ağız Sağlığı", "Misal Diş Hekimi", "Taslak Dental"];
function sahteGoogle() {
    execFileSync("openssl", ["req", "-x509", "-newkey", "rsa:2048", "-nodes", "-keyout", kok + "/k.pem", "-out", kok + "/c.pem", "-days", "2", "-subj", "/CN=places.googleapis.com", "-addext", "subjectAltName=DNS:places.googleapis.com"], { stdio: "ignore" });
    const s = https.createServer({ key: fs.readFileSync(kok + "/k.pem"), cert: fs.readFileSync(kok + "/c.pem") }, (q, y) => {
        let g = ""; q.on("data", d => g += d).on("end", () => {
            const i = JSON.parse(g), ilce = /Üsküdar/.test(i.textQuery) ? "Üsküdar" : "Kadıköy";
            y.setHeader("content-type", "application/json");
            y.end(JSON.stringify({ places: adlar.slice(0, i.pageSize).map((ad, n) => ({ id: ilce + n, displayName: { text: ad }, formattedAddress: `${n % 2 ? "Örnek" : "Numune"} Mah., Deneme Sok. No:${n + 3}, ${ilce}/İstanbul`, nationalPhoneNumber: `(0216) 000 00 ${String(n + 1).padStart(2, "0")}`, websiteUri: n % 3 === 2 ? undefined : "https://ornek.invalid/", googleMapsUri: "https://maps.google.com/", rating: 4 + (n * 3 % 10) / 10, userRatingCount: 18 + n * 23 })) }));
        });
    }).listen(0);
    // Uygulama Google'a bu vekil üzerinden gider; başka adrese çıkış yok
    return http.createServer().on("connect", (q, sok) => {
        if (!q.url.startsWith("places.googleapis.com")) return sok.end("HTTP/1.1 403 Forbidden\r\n\r\n");
        const u = net.connect(s.address().port, "127.0.0.1", () => { sok.write("HTTP/1.1 200 OK\r\n\r\n"); u.pipe(sok).pipe(u); });
        u.on("error", () => sok.destroy()); sok.on("error", () => u.destroy());
    }).listen(0);
}
const sql = k => execFileSync("python3", ["-c", "import sqlite3,sys;d=sqlite3.connect(sys.argv[1],timeout=10);d.executescript(sys.argv[2])", veri + "/firmaradar.db", k]);

(async () => {
    const vekil = sahteGoogle(); await new Promise(r => setTimeout(r, 200));
    const site = spawn("dotnet", ["FirmaRadar.dll"], { cwd: kok + "/site", stdio: ["ignore", fs.openSync(kok + "/site.log", "w"), "inherit"], env: { ...process.env, ASPNETCORE_URLS: B, VeriKlasoru: veri, HTTPS_PROXY: `http://127.0.0.1:${vekil.address().port}`, https_proxy: "", NO_PROXY: "", no_proxy: "", SSL_CERT_FILE: kok + "/c.pem" } });
    const kapat = () => site.kill(); process.on("exit", kapat);
    for (let i = 0; i < 60; i++) { if (await fetch(B + "/saglik").then(r => r.ok, () => false)) break; await new Promise(r => setTimeout(r, 300)); }

    const b = await chromium.launch();
    const ac = async (boy = "masa", durum) => {
        const [w, h] = BOYUTLAR[boy], c = await b.newContext({ viewport: { width: w, height: h }, locale: "tr-TR", storageState: durum, hasTouch: w < 900, isMobile: w < 900 });
        await c.route(u => !u.href.startsWith(B) && !u.href.startsWith("data:") && !u.href.startsWith("blob:"), r => r.abort());
        const p = await c.newPage(); p.setDefaultTimeout(8000);
        p.on("pageerror", e => sorun("betik", p.url(), e.message));
        p.on("console", m => m.type() === "error" && !/status of 404/.test(m.text()) && sorun("konsol", p.url(), m.text()));
        p.on("response", r => { if (r.status() >= 400 && !r.url().endsWith("/yok")) sorun(r.status(), r.url()); });
        p.on("dialog", d => d.accept());
        return p;
    };
    const doldur = async (p, o, on = "") => { for (const [k, v] of Object.entries(o)) await p.fill(`${on}[name=${k}]`, v); };
    const gir = async (p, e) => { await p.goto(B + "/giris"); await doldur(p, { email: e, password: SIFRE }); await p.click("button[type=submit]"); };
    const yazi = p => p.innerText("body");

    // Kurulum ve ayarlar
    const y = await ac(); await y.goto(B);
    await doldur(y, { code: fs.readFileSync(veri + "/kurulum-kodu.txt", "utf8"), fullName: "Yönetici", email: "y@test.co", password: SIFRE }); await y.click("button[type=submit]");
    await gir(y, "y@test.co"); bekle("yönetici girişi", !y.url().includes("giris"));
    await y.goto(B + "/yonetim/ayarlar");
    await doldur(y, { DestekEposta: "destek@ornek.com", Unvan: "Deneme Yazılım", Adres: "İstanbul", GoogleKey: "deneme", SmtpHost: "127.0.0.1", SmtpAdres: "a@ornek.com", SmtpSifre: "x", HavaleBanka: "Deneme Bankası", HavaleAlici: "Deneme Yazılım", HavaleIban: "TR330006100519786457841326" });
    await y.click(".fr-kaydet button"); bekle("site ayarları", (await yazi(y)).includes("Ayarlar kaydedildi"));

    // Marka: renk değiştir, logo yükle, geri al
    await y.goto(B + "/yonetim/marka"); await y.waitForTimeout(600); await y.screenshot({ path: shot + "/marka.png", fullPage: true });
    await y.fill("#Renk", "#7A3FC2"); await y.fill("#MarkaAdi", "Deneme Marka"); await y.waitForTimeout(300);
    await Promise.all([y.waitForNavigation({ timeout: 40000 }), y.click("#markaKaydet")]);
    bekle("marka rengi kaydedildi", (await yazi(y)).includes("Marka kaydedildi")); await y.waitForTimeout(600);
    bekle("marka ekranı yeniden açılır", await y.evaluate(() => document.getElementById("oSimge").getContext("2d").getImageData(90, 90, 1, 1).data[0] > 120));
    await y.screenshot({ path: shot + "/marka-mor.png", fullPage: true });
    const png = Buffer.from(await y.evaluate(() => { const c = document.createElement("canvas"); c.width = c.height = 600; const x = c.getContext("2d"); x.fillStyle = "#e0532f"; x.beginPath(); x.arc(300, 300, 290, 0, 7); x.fill(); return c.toDataURL().split(",")[1]; }), "base64");
    await y.setInputFiles("#logoDosya", { name: "logo.png", mimeType: "image/png", buffer: png }); await y.waitForTimeout(300);
    await Promise.all([y.waitForNavigation({ timeout: 40000 }), y.click("#markaKaydet")]);
    bekle("logo yüklendi", (await y.getAttribute(".fr-brand-icon", "src")).startsWith("/marka/"));
    const z0 = await ac(); await z0.goto(B + "/giris"); await z0.screenshot({ path: shot + "/marka-giris.png" });
    await y.goto(B + "/yonetim/marka/guncelleme-ekrani"); await y.screenshot({ path: shot + "/guncelleme.png" });
    await y.goto(B + "/yonetim/marka"); await y.waitForTimeout(300); await y.click("text=Varsayılan logoya dön"); await y.waitForTimeout(400);
    await y.fill("#Renk", "#1D9E75"); await y.fill("#MarkaAdi", "FirmaRadar"); await y.waitForTimeout(300);
    await Promise.all([y.waitForNavigation({ timeout: 40000 }), y.click("#markaKaydet")]); await y.waitForTimeout(400);
    fs.copyFileSync(veri + "/marka/paylasim.png", shot + "/paylasim.png"); fs.copyFileSync(veri + "/marka/firmaradar-1170x2532.png", shot + "/acilis.png");

    // Tanıtım sayfası ve talep
    const z = await ac(); await z.goto(B + "/"); await z.waitForTimeout(3200);
    bekle("radar 5 firma buldu", (await z.innerText("[data-say]")) === "5");
    await z.click("[data-sektor='2']"); await z.waitForTimeout(3000); bekle("sektör değişince yeniden tarar", (await z.innerText("[data-say]")) === "4");
    await z.click("#s-mail"); bekle("ekran sekmesi", await z.isVisible("#e-mail"));
    await doldur(z, { fullName: "Demo Kişi", phone: "0532 000 00 00", email: "d@ornek.com" }); await z.click("#demo button"); bekle("talep formu", (await yazi(z)).includes("Talebiniz bize ulaştı"));

    // Müşteri: kayıt, arama, kaydetme, çöp kutusu
    const m = await ac(); await m.goto(B + "/kayit");
    await doldur(m, { companyName: "Çınar Yazılım", fullName: "Deneme Kişi", email: "m@test.co", password: SIFRE }); await m.check("[name=terms]"); await m.click("button[type=submit]");
    await gir(m, "m@test.co"); await m.goto(B + "/mail"); bekle("denemede mail kapalı", (await yazi(m)).includes("Paketleri gör"));
    // Havale ile paket al, yönetici tek tıkla onaylasın
    await m.goto(B + "/paketim"); const kart = m.locator(".billing-plan-card", { hasText: "Pro" }); await kart.locator("[name=terms]").check(); await kart.locator("button[type=submit]").click();
    bekle("havale siparişi", m.url().includes("/paketim/havale/")); await m.screenshot({ path: shot + "/havale.png", fullPage: true });
    const cepHavale = await ac("cep", await m.context().storageState()); await cepHavale.goto(m.url()); await cepHavale.screenshot({ path: shot + "/havale-cep.png" });
    await m.click("button:has-text('Ödemeyi yaptım')"); bekle("ödeme bildirimi", (await yazi(m)).includes("Bildiriminiz alındı"));
    await y.goto(B + "/yonetim"); await y.screenshot({ path: shot + "/yonetim-havale.png" }); await y.click("text=Ödendi, paketi aç"); bekle("havale onayı", (await yazi(y)).includes("paketi açıldı"));

    // Ücretsiz arama: Google'a gitmeden, e-postası hazır firmalar
    await m.goto(B + "/firma-ara"); await m.fill("#districtInput", "Kağıthane"); await m.press("#districtInput", "Enter"); await m.fill("[name=customSector]", "Diş kliniği");
    // Sektörlerde "hepsini seç": alan, bütün sektörler, süzülmüş liste
    const secili = () => m.locator(".sector-checkbox:checked").count(), tum = await m.locator(".sector-checkbox").count(), alan = m.locator(".fr-sector-group").first();
    await m.click("#sectorToggle"); await alan.locator("[data-alan-hepsi]").check(); bekle("alanın hepsi seçilir", await secili() === await alan.locator(".sector-checkbox").count() && !await alan.evaluate(x => x.open));
    await m.screenshot({ path: shot + "/hepsini-sec.png", fullPage: true });
    await m.check("#tumSektorler"); bekle("tüm sektörler seçilir", await secili() === tum && tum > 200); await m.uncheck("#tumSektorler"); bekle("tüm sektörler kalkar", await secili() === 0);
    await m.fill("#sectorFilter", "sigorta"); await m.check("#tumSektorler"); bekle("arama doluyken yalnızca görünenler seçilir", await secili() > 0 && await secili() < 5); await m.uncheck("#tumSektorler"); await m.fill("#sectorFilter", "");
    await m.selectOption("#iletisimFiltre", "eposta-ve-telefon"); await m.click("#searchForm [type=submit]"); await m.waitForSelector(".place-checkbox");
    bekle("ücretsiz arama 15 firma", await m.locator(".place-checkbox").count() === 15 && (await yazi(m)).includes("15 tanesinin e-postası var")); await m.screenshot({ path: shot + "/ucretsiz-ara.png", fullPage: true });
    const cepAra = await ac("cep", await m.context().storageState()); await cepAra.goto(B + "/firma-ara"); await cepAra.screenshot({ path: shot + "/ucretsiz-ara-cep.png" });
    await m.locator(".place-checkbox").first().check(); await m.click("[name=saveMode][value=selected]"); bekle("ücretsiz firma e-postasıyla kaydedildi", (await yazi(m)).includes("1 tanesinin e-postası hazır") && await m.locator(".place-checkbox").count() === 14);

    await m.goto(B + "/firma-ara"); await m.check("[name=source][value=google]"); bekle("kaynak değişince seçenekler değişir", await m.isVisible("#depthSelect") && !await m.isVisible("#iletisimFiltre")); await m.fill("#cityInput", "İstanbul");
    for (const d of ["Kadıköy", "Üsküdar"]) { await m.fill("#districtInput", d); await m.press("#districtInput", "Enter"); }
    await m.fill("[name=customSector]", "Diş kliniği"); await m.click("#searchForm [type=submit]"); await m.waitForSelector(".place-checkbox");
    bekle("arama sonucu 24", await m.locator(".place-checkbox").count() === 24);
    const araBoy = await m.evaluate(() => document.querySelector(".place-checkbox").getBoundingClientRect().top + scrollY); await m.setViewportSize({ width: 1366, height: 820 });
    await m.evaluate(t => scrollTo(0, t - 330), araBoy); await m.waitForTimeout(300); await m.screenshot({ path: shot + "/tanitim-ara.png" });
    await m.setViewportSize({ width: 390, height: 780 }); await m.waitForTimeout(300); await m.evaluate(() => { const e = document.querySelector(".place-checkbox"); scrollTo(0, e.getBoundingClientRect().top + scrollY - 210); }); await m.waitForTimeout(300); await m.screenshot({ path: shot + "/tanitim-ara-cep.png" }); await m.setViewportSize({ width: 1366, height: 850 });
    await m.click("[name=saveMode][value=all]"); bekle("firmalar kaydedildi", (await yazi(m)).match(/2\d firma/));
    await m.goto(B + "/firmalar"); const once = await m.locator(".leads-table tbody tr").count();
    await m.locator(".leads-table a", { hasText: "Detay" }).first().click(); await m.waitForLoadState(); await m.locator("form[action*='/firmalar/sil'] button").click(); await m.waitForLoadState(); bekle("çöp kutusuna taşındı", (await yazi(m)).includes("çöp kutusuna"));
    await m.goto(B + "/firmalar/cop-kutusu"); await m.click("text=Geri al"); bekle("geri alındı", (await yazi(m)).includes("geri alındı")); await m.goto(B + "/firmalar"); bekle("liste tam", await m.locator(".leads-table tbody tr").count() === once);

    // Dolu ekranlar için örnek durumlar
    sql("UPDATE Leads SET Email='info'||Id||'@ornek.com', EmailStatus='Bulundu' WHERE Id%4<>0; UPDATE Leads SET Status=CASE Id%7 WHEN 0 THEN 'Müşteri Oldu' WHEN 1 THEN 'Aranacak' WHEN 2 THEN 'Teklif Gönderildi' WHEN 3 THEN 'Görüşüldü' ELSE Status END");
    await m.goto(B + "/ayarlar/mail"); await doldur(m, { SmtpHost: "127.0.0.1", MailAddress: "a@ornek.com", MailPassword: "x", SenderName: "Çınar" }); await m.click(".fr-content form button[type=submit]");
    // Yöneticinin mail ayarı: Plesk seçilince sunucu adresten dolar
    await y.goto(B + "/ayarlar"); await y.click("a[href='/ayarlar/mail']"); await y.selectOption("#saglayici", { index: 1 }); await y.fill("[name=MailAddress]", "tanitim@ornek.com"); await y.press("[name=MailAddress]", "Tab");
    bekle("Plesk sunucusu kendiliğinden doldu", await y.inputValue("[name=SmtpHost]") === "mail.ornek.com" && await y.inputValue("[name=SmtpPort]") === "465"); await y.fill("[name=MailPassword]", "x"); await y.screenshot({ path: shot + "/mail-ayar.png" });
    await y.click("text=Kaydet >> nth=0"); bekle("yönetici mail ayarı kaydı", (await yazi(y)).includes("Mail ayarları kaydedildi"));
    // Tasarımlı ürün mailleri: yönetici hesaba kopyalar, müşteri düzenler, önizler, kendine dener
    await y.goto(B + "/mail-sablonlari"); await y.selectOption("[name=tenantId]", { index: 1 }); await y.click("text=Ürün tasarımlarını kopyala >> nth=-1"); bekle("ürün tasarımları kopyalandı", (await yazi(y)).includes("6 şablon kopyalandı"));
    await m.goto(B + "/mail-sablonlari"); const duzenler = await m.locator("a[href*='/mail-sablonlari/duzenle/']").evaluateAll(x => x.map(a => a.getAttribute("href"))); bekle("6 ürün maili", duzenler.length === 6);
    for (const [i, u] of duzenler.entries()) {
        await m.goto(B + u); await m.waitForSelector("#sablonOnizleme[srcdoc]"); const html = await m.getAttribute("#sablonOnizleme", "srcdoc");
        for (const [boy, w] of [["genis", 680], ["cep", 390]]) {
            const c = await b.newContext({ viewport: { width: w, height: 600 }, deviceScaleFactor: 2 }), s = await c.newPage(); await s.setContent(html, { waitUntil: "load" });
            const [tasma, kirik] = await s.evaluate(() => [document.documentElement.scrollWidth - innerWidth, [...document.images].filter(r => !r.naturalWidth).length]);
            if (tasma > 0 || kirik) sorun("ürün maili", u, boy, "taşma", tasma, "kırık görsel", kirik);
            await s.screenshot({ path: `${shot}/mail-${i}-${boy}.png`, fullPage: true }); await c.close();
        }
    }
    await m.click("[data-buton-ekle]"); await m.keyboard.type("Fiyatları gör: https://ornek.com/fiyat"); await m.waitForFunction(() => /href="https:\/\/ornek\.com\/fiyat"[^>]*inline-block/.test(document.querySelector("#sablonOnizleme").srcdoc)); bekle("buton ekle önizlemede", true);
    await m.fill("#Heading", "Yeni başlık"); await m.waitForFunction(() => document.querySelector("#sablonOnizleme").srcdoc.includes("Yeni ba")); await m.screenshot({ path: shot + "/sablon-duzenle.png" });
    await m.setViewportSize({ width: 390, height: 780 }); await m.screenshot({ path: shot + "/sablon-duzenle-cep.png", fullPage: true }); bekle("şablon düzenleme cepte taşmıyor", await m.evaluate(() => document.documentElement.scrollWidth <= innerWidth)); await m.setViewportSize({ width: 1366, height: 850 });
    await m.click("#sablonForm button[type=submit]"); bekle("şablon kaydı", (await yazi(m)).includes("güncellendi"));
    // İletim testi: burada mail sunucusu yok; ulaşılamadığını ve nedenini yazmalı
    await m.goto(B + "/mail-sablonlari"); await m.click("text=Mail ulaşmıyor mu?"); await m.click("button[formaction$='iletim-testi']"); await m.waitForSelector("#iletimSonuc"); const iletim = await m.innerText("#iletimSonuc"); bekle("iletim testi nedeni yazar", /1\. kısa düz yazı: GÖNDERİLEMEDİ\. Mail sunucusuna bağlanılamadı/.test(iletim));
    await m.screenshot({ path: shot + "/iletim.png" }); await m.setViewportSize({ width: 390, height: 780 }); await m.screenshot({ path: shot + "/iletim-cep.png" }); await m.setViewportSize({ width: 1366, height: 850 });
    // WhatsApp: hazır mesaj firma adıyla açılır, "Gönderdim" deyince sıradan düşer
    for (const [ad, tel] of [["Mavi Kafe & Bistro", "0532 000 00 01"], ["Deniz Lokantası", "0533 000 00 02"], ["Köşe Fırın", "0534 000 00 03"]]) { await m.goto(B + "/firmalar/ekle"); await m.fill("[name=CompanyName]", ad); await m.fill("[name=Phone]", tel); await m.locator("form:has([name=CompanyName]) button[type=submit]").first().click(); await m.waitForLoadState(); }
    let wa = ""; await m.context().route("https://wa.me/**", r => { wa = r.request().url(); r.fulfill({ contentType: "text/html", body: "ok" }); });
    await m.goto(B + "/whatsapp"); await m.click(".metin-kutu > summary"); await m.click("#waDurumlar button[data-kod=siteyok]"); bekle("WhatsApp örnek mesajı dolu", (await m.inputValue("#waMesaj")).startsWith("Merhaba, nasılsınız?")); await m.fill("#waMesaj", "Merhaba {FirmaAdi}, nasılsınız?"); const kafe = m.locator("#waListe li", { hasText: "Mavi Kafe" });
    { const [acilan] = await Promise.all([m.waitForEvent("popup"), kafe.locator("[data-wa-ac]").click()]); await acilan.waitForLoadState(); await acilan.close(); }
    bekle("WhatsApp hazır mesajla açılır", wa.startsWith("https://wa.me/905320000001") && new URL(wa).searchParams.get("text") === "Merhaba Mavi Kafe & Bistro, nasılsınız?");
    await m.screenshot({ path: shot + "/wa.png" }); await m.setViewportSize({ width: 390, height: 780 }); await kafe.scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/wa-cep.png", fullPage: true }); await m.setViewportSize({ width: 1366, height: 850 });
    await kafe.locator("[data-sonuc=gonderildi]").click(); await kafe.waitFor({ state: "detached" }); bekle("gönderilen sıradan düşer", await m.innerText("#waBugun") === "1");
    await m.reload(); await m.click(".metin-kutu > summary"); await m.click("#waDurumlar button[data-kod=siteyok]"); bekle("WhatsApp mesajı hatırlanır, geçmiş dolar", await m.inputValue("#waMesaj") === "Merhaba {FirmaAdi}, nasılsınız?" && (await m.innerText("body")).includes("Mavi Kafe"));
    { const eski = m.locator("#waGecmis li", { hasText: "Mavi Kafe" }); const [acilan] = await Promise.all([m.waitForEvent("popup"), eski.locator("[data-wa-ac]").click()]); await acilan.waitForLoadState(); await acilan.close(); bekle("cevap verene ikinci mesaj", new URL(wa).searchParams.get("text").startsWith("Çok teşekkür ederim.")); await eski.locator("[data-sonuc=cevap]").click(); await m.locator("#waGecmis .fr-status", { hasText: "Görüşüldü" }).waitFor(); }
    // Tek tek mail: metin firma adıyla dolar, gitmeyen mailin nedeni yazar, geçilen sıradan düşer
    await m.goto(B + "/firmalar/ekle"); await m.fill("[name=CompanyName]", "Tek Mail Kafe"); await m.fill("[name=Email]", "tek@ornek.invalid"); await m.locator("form:has([name=CompanyName]) button[type=submit]").first().click(); await m.waitForLoadState();
    { await m.goto(B + "/tek-mail"); const f = m.locator("#tmListe li", { hasText: "Tek Mail Kafe" }); await f.locator("[data-yaz]").click(); bekle("tek mail firma adıyla dolar", (await f.locator("[name=subject]").inputValue()).startsWith("Tek Mail Kafe için") && (await f.locator("[name=body]").inputValue()).startsWith("Merhaba, nasılsınız?"));
      await f.locator("[name=templateId]").selectOption({ label: "Tasarımlı Tanıtım" }); await f.locator("[data-mail-onizle]").click(); await m.waitForSelector("#mailOnizleModal.show"); await m.waitForTimeout(500); bekle("tek mailde tasarım önizlenir", (await m.frameLocator(".mail-onizle").locator("h1").count()) === 1); await m.screenshot({ path: shot + "/tek-tasarim.png" }); await m.click("#mailOnizleModal .btn-close"); await m.waitForSelector("#mailOnizleModal", { state: "hidden" });
      await f.locator("[name=templateId]").selectOption(""); bekle("düz yazıya dönülür", (await f.locator("[name=body]").inputValue()).startsWith("Merhaba, nasılsınız?"));
      await f.locator("[data-gonder]").click(); await m.waitForFunction(() => [...document.querySelectorAll("#tmListe [role=alert]")].some(x => x.textContent), null, { timeout: 30000 }); bekle("tek mail gitmezse nedeni yazar", /bağlanılamadı|Mail ayarları/.test(await f.locator("[role=alert]").innerText()));
      await m.screenshot({ path: shot + "/tek.png" }); await f.locator("[data-gec]").click(); await f.waitFor({ state: "detached" }); await m.goto(B + "/tek-mail"); bekle("geçilen firma geçmişte", (await m.innerText("#tmGecmis")).includes("Tek Mail Kafe")); }
    // Seçilenlere sırayla: her firmaya kendi adıyla ayrı mail; durdurma ve üst üste hata
    const firmaEkle = async (ad, alan, deger) => { await m.goto(B + "/firmalar/ekle"); await m.fill("[name=CompanyName]", ad); await m.fill(`[name=${alan}]`, deger); await m.locator("form:has([name=CompanyName]) button[type=submit]").first().click(); await m.waitForLoadState(); };
    for (const n of [1, 2, 3]) await firmaEkle("Sıra Kafe " + n, "Email", `sira${n}@ornek.invalid`);
    {
        const giden = []; let hata = null;
        await m.route("**/tek-mail/gonder", r => { const v = Object.fromEntries([...r.request().postData().matchAll(/name="(\w+)"\r\n\r\n([\s\S]*?)\r\n--/g)].map(x => [x[1], x[2]])); giden.push(v); r.fulfill({ json: { hata } }); });
        const sec = async sn => { await m.goto(B + "/tek-mail"); for (const n of [1, 2, 3]) await m.locator("#tmListe li", { hasText: "Sıra Kafe " + n }).locator("[data-sec]").check(); await m.evaluate(s => { const x = document.getElementById("tsBekle"); if (![...x.options].some(o => +o.value === s)) x.add(new Option(s, s)); x.value = s; }, sn); };
        await m.goto(B + "/tek-mail"); bekle("seçim yokken ayar kapalı", !(await m.isVisible("#tsAyar")));
        await sec(45); await m.selectOption("#tsBekle", "20"); await m.reload(); bekle("bekleme süresi hatırlanır", (await m.inputValue("#tsBekle")) === "20");
        await sec(20); await m.selectOption("#tsTasarim", { label: "Tasarımlı Tanıtım" });
        bekle("tasarım seçilince kendi metni gelir", (await m.inputValue("#tsMetin")) === "t" && (await m.innerText("#tsBasla")).includes("3 firmaya"));
        await m.locator("#tsKutu").scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/sira-mail.png" });
        await m.click("#tsOnizle"); await m.waitForSelector("#mailOnizleModal.show"); await m.waitForTimeout(400); bekle("sırayla gönderimde önizleme", (await m.frameLocator(".mail-onizle").locator("h1").count()) === 1); await m.click("#mailOnizleModal .btn-close"); await m.waitForSelector("#mailOnizleModal", { state: "hidden" });
        await m.setViewportSize({ width: 390, height: 780 }); await m.locator("#tsKutu").scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/sira-mail-cep.png" }); await m.setViewportSize({ width: 1366, height: 850 });
        await sec(1); await m.selectOption("#tsTasarim", { label: "Tasarımlı Tanıtım" }); await m.click("#tsBasla"); await m.waitForFunction(() => document.getElementById("tsYazi").textContent.startsWith("Bitti"), null, { timeout: 15000 });
        bekle("üç firmaya ayrı ayrı gider", giden.length === 3 && new Set(giden.map(x => x.id)).size === 3 && giden.every(x => x.templateId && x.subject && x.body && !x.subject.includes("{")) && (await m.innerText("#tsYazi")) === "Bitti: 3 gönderildi.");
        await m.screenshot({ path: shot + "/sira-mail-bitti.png" });
        giden.length = 0; await sec(30); await m.click("#tsBasla"); await m.waitForFunction(() => document.getElementById("tsYazi").textContent.includes("sn sonra")); await m.click("#tsDur"); await m.waitForFunction(() => document.getElementById("tsYazi").textContent.startsWith("Durduruldu"));
        bekle("durdurunca kalanlara gitmez, düz yazı kendi adıyla", giden.length === 1 && giden[0].templateId === "" && giden[0].subject.startsWith("Sıra Kafe"));
        giden.length = 0; hata = "550 reddedildi"; await sec(0); await m.click("#tsBasla"); await m.waitForFunction(() => document.getElementById("tsYazi").textContent.startsWith("Bitti")); bekle("üst üste iki hatada durur", giden.length === 2 && (await m.innerText("#tsYazi")).includes("Üst üste iki"));
        await m.unroute("**/tek-mail/gonder");
    }
    // WhatsApp sırayla: "Gönderdim, sıradakini aç" işaretler ve bir sonrakini aynı sekmede açar
    for (const n of [1, 2, 3]) await firmaEkle("Sıra Berber " + n, "Phone", "0535 000 00 0" + n);
    {
        await m.goto(B + "/whatsapp"); const once = +(await m.innerText("#waBugun")); for (const n of [1, 2, 3]) await m.locator("#waListe li", { hasText: "Sıra Berber " + n }).locator("[data-sec]").check();
        await m.locator("#wsKutu").scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/sira-wa-sec.png" });
        await m.click("#wsBasla"); const no = () => wa.match(/wa\.me\/(\d+)/)?.[1], acilanlar = []; wa = "";
        const [pencere] = await Promise.all([m.waitForEvent("popup"), m.click("#wsAc")]); await pencere.waitForLoadState(); acilanlar.push(no());
        await m.waitForSelector("#wsSonraki"); await m.screenshot({ path: shot + "/sira-wa.png" }); await m.setViewportSize({ width: 390, height: 780 }); await m.locator("#wsDurum").scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/sira-wa-cep.png" }); await m.setViewportSize({ width: 1366, height: 850 });
        await m.click("#wsSonraki"); for (let i = 0; i < 40 && no() === acilanlar[0]; i++) await m.waitForTimeout(100); acilanlar.push(no());
        await m.click("#wsSonraki"); for (let i = 0; i < 40 && no() === acilanlar[1]; i++) await m.waitForTimeout(100); acilanlar.push(no());
        await m.click("#wsAtla"); await m.waitForFunction(() => document.getElementById("wsYazi").textContent.startsWith("Bitti")); await m.waitForTimeout(400);
        bekle("WhatsApp üç ayrı numarayı sırayla açar", new Set(acilanlar).size === 3 && acilanlar.every(x => /^90535/.test(x)));
        bekle("yazılan ikisi işaretlenir, atlanan kalır", (await m.innerText("#wsYazi")) === "Bitti: 2 firmaya yazıldı." && +(await m.innerText("#waBugun")) === once + 2);
        await m.click("#wsBitir"); await m.waitForLoadState(); bekle("atlanan listede", (await m.locator("#waListe li", { hasText: "Sıra Berber" }).count()) === 1);
    }
    // Firmalarım'da seçip gönderim ekranına taşıma; Bugün listesi ve tek dokunuşluk sonuçlar
    {
        await m.goto(B + "/firmalar?search=Kafe"); for (const n of [1, 2]) await m.locator(".leads-table tr", { hasText: "Sıra Kafe " + n }).locator("[data-fl]").check();
        bekle("seçim çubuğu sayar", (await m.innerText("#flSayi")) === "2 firma seçildi" && (await m.innerText("#flMail")).includes("(2)") && !(await m.isVisible("#flWa"))); await m.screenshot({ path: shot + "/bugun-secim.png" });
        await m.setViewportSize({ width: 390, height: 780 }); await m.locator(".leads-table tr", { hasText: "Sıra Kafe 1" }).scrollIntoViewIfNeeded(); await m.screenshot({ path: shot + "/bugun-secim-cep.png" }); await m.setViewportSize({ width: 1366, height: 850 });
        await m.click("#flMail"); await m.waitForLoadState(); bekle("seçilenler işaretli gelir", (await m.locator("#tmListe li").count()) === 2 && (await m.innerText("#tsSayi")) === "2 firma seçildi" && await m.isVisible("#tsAyar"));
        await m.goto(B + "/whatsapp?tur=hatirlatma&kim=hepsi"); bekle("hatırlatma metni seçili", (await m.inputValue("#waMesaj")).includes("hatırlatmak istedim"));
        await m.goto(B + "/whatsapp"); bekle("normal açılışta ilk metin", !(await m.inputValue("#waMesaj")).includes("hatırlatmak istedim"));
        const detay = async ad => { await m.goto(B + "/firmalar?search=" + encodeURIComponent(ad)); await m.locator(".leads-table a", { hasText: "Detay" }).first().click(); await m.waitForLoadState(); };
        const gun = await m.evaluate(() => { const d = new Date(); return new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10); });
        for (const n of [1, 2, 3]) { await detay("Sıra Berber " + n); await m.fill("[name=tarih]", gun); await m.click("button[value=tarih]"); await m.waitForLoadState(); } await m.screenshot({ path: shot + "/bugun-detay.png", fullPage: true });
        // Üç gün önce yazılmış gibi: ikisi mail, biri WhatsApp
        sql("UPDATE Leads SET Status='Mail Atıldı', FollowUpAt=date('now','-1 day')||' 00:00:00' WHERE CompanyName IN ('Sıra Kafe 1','Sıra Kafe 2'); UPDATE Leads SET Status='WhatsApp Yazıldı', FollowUpAt=date('now')||' 00:00:00' WHERE CompanyName='Köşe Fırın'; UPDATE Leads SET FollowUpAt=date('now','-2 day')||' 00:00:00' WHERE CompanyName LIKE 'Sıra Berber%';");
        await m.goto(B + "/panel"); bekle("hatırlatılacaklar panelde", (await m.locator("#bgHatirlat li").count()) === 3 && (await m.innerText("#bugun")).includes("Sırayla mail (2)")); const s = m.locator("#bgAra li", { hasText: "Sıra Berber 1" }); bekle("bugün aranacaklar panelde", (await m.locator("#bgAra li").count()) === 3 && (await s.locator("a[href^='tel:']").count()) === 1);
        await m.screenshot({ path: shot + "/bugun.png", fullPage: true }); await m.setViewportSize({ width: 390, height: 780 }); await m.screenshot({ path: shot + "/bugun-cep.png", fullPage: true }); await m.setViewportSize({ width: 1366, height: 850 });
        await s.locator("summary").click(); bekle("diğer sonuçlar açılır", await s.locator("button[value=teklif]").isVisible() && await s.locator("[name=tarih]").isVisible()); await m.screenshot({ path: shot + "/bugun-diger.png" });
        await m.click("text=Sırayla mail (2)"); await m.waitForLoadState(); bekle("hatırlatma maili hazır", (await m.innerText("#tsOrnek")).includes("hatırlatma") && (await m.innerText("#tsSayi")) === "2 firma seçildi"); await m.screenshot({ path: shot + "/bugun-hatirlat.png" }); await m.goto(B + "/panel");
        await s.locator("button[value=acmadi]").click(); await m.waitForLoadState(); bekle("sonuç işlenen firma düşer", (await m.locator("#bgAra li", { hasText: "Sıra Berber 1" }).count()) === 0 && (await yazi(m)).includes("yarın yeniden aranacak"));
    }
    // Yöneticinin firma alanları: sayılar, süzme, elle atama ve firmaya göre mesaj
    {
        const ek = (ad, sektor, site, durum, bulgu, no) => `INSERT INTO Leads (CompanyName, Sector, Website, SiteState, SiteFeatures, Email, Phone, City, District, Status, CreatedAt) VALUES ('${ad}','${sektor}',${site ? `'${site}'` : "NULL"},${durum ? `'${durum}'` : "NULL"},${bulgu ? `'${bulgu}'` : "NULL"},'alan${no}@ornek.invalid','0536 000 00 0${no}','İstanbul','Kadıköy','Yeni','2026-01-01 10:00:0${no}');`;
        sql(ek("Numune Kafe", "Kafe", null, null, null, 1) + ek("Deneme Restoran", "Restoran", "https://deneme.invalid", "Ok", "menu", 2) + ek("Taslak Bistro", "Restoran", "https://taslak.invalid", "Ok", "qr", 3) + ek("Örnek Kuaför", "Kuaför", "https://kuafor.invalid", "Ok", null, 4) + ek("Temsili Berber", "Berber", null, null, null, 5) + ek("Misal Oto", "Oto Servis", null, null, null, 6) + ek("Kapalı Kafe", "Kafe", "https://kapali.invalid", "Unclear", null, 7));
        await y.goto(B + "/firmalar"); bekle("alanlar sayılı", (await y.locator(".alanlar a").count()) === 8); await y.screenshot({ path: shot + "/alan.png", fullPage: true });
        await y.setViewportSize({ width: 390, height: 780 }); await y.screenshot({ path: shot + "/alan-cep.png" }); await y.setViewportSize({ width: 1366, height: 850 });
        await y.click(".alanlar a:has-text('Elle bakılacak')"); await y.waitForLoadState(); bekle("alan süzer", (await y.locator(".leads-table tbody tr").count()) === 1); await y.locator("[data-fl]").check(); await y.screenshot({ path: shot + "/alan-elle.png" });
        await Promise.all([y.waitForNavigation(), y.selectOption("#flAlan [name=secim]", "eksik")]); bekle("alan elle atanır", (await yazi(y)).includes("1 firmanın alanı değiştirildi"));
        await y.goto(B + "/firmalar?alan=qr-yok"); bekle("atanan firma yeni alanında", (await y.locator(".leads-table tbody tr").count()) === 2); await y.check("#flHepsi"); await y.click("#flMail"); await y.waitForLoadState();
        bekle("alanın maili seçili", (await y.innerText("#tsSayi")) === "2 firma seçildi" && (await y.innerText("#tsOrnek")).includes("QR menü")); await y.screenshot({ path: shot + "/alan-mail.png" });
        // Kafe ve kuaför birlikte: her biri kendi ürününün mesajını alır; QR menüsü olan "hepsini seç" ile işaretlenmez
        await y.goto(B + "/tek-mail"); const konu = async ad => { const l = y.locator("#tmListe li", { hasText: ad }); await l.locator("[data-yaz]").click(); const k = await l.locator("[name=subject]").inputValue(); await l.locator("[data-vazgec]").click(); return k; };
        bekle("firmaya göre mesaj", (await konu("Örnek Kuaför")).includes("randevu") && (await konu("Deneme Restoran")).includes("QR menü"));
        await y.check("#tsHepsi"); bekle("ürünü olan seçilmez", !(await y.locator("#tmListe li", { hasText: "Taslak Bistro" }).locator("[data-sec]").isChecked()) && await y.locator("#tmListe li", { hasText: "Örnek Kuaför" }).locator("[data-sec]").isChecked());
        // Sade yerleşim: panelden alana tek dokunuş, satırdan tek firmaya mail, alan sekmeler arasında korunur
        await y.goto(B + "/panel"); await y.locator("#bgAlan li", { hasText: "Sitesi var, QR menüsü yok" }).locator("a[href^='/tek-mail']").click(); await y.waitForLoadState(); bekle("panelden alana geçilir", y.url().endsWith("/tek-mail?alan=qr-yok") && (await y.locator("#tmListe li").count()) >= 1);
        await y.click(".fr-ust-sekme a:has-text('WhatsApp')"); await y.waitForLoadState(); bekle("alan WhatsApp'ta korunur", y.url().endsWith("/whatsapp?kim=hepsi&alan=qr-yok"));
        await y.goto(B + "/firmalar?search=Deneme%20Restoran"); await y.click(".leads-row-actions a:has-text('Mail')"); await y.waitForLoadState(); bekle("satırdan tek firmaya mail", (await y.locator("#tmListe li").count()) === 1);
        await y.goto(B + "/firmalar"); bekle("süzgeç kapalı başlar", !(await y.isVisible("#siteFiltre"))); await y.click(".firma-ara-cubuk summary"); await y.selectOption("#siteFiltre", "yok"); await y.click(".firma-suzgec button"); await y.waitForLoadState(); bekle("süzgeç çalışır, açık kalır", y.url().includes("site=yok") && await y.isVisible("#siteFiltre"));
        await y.setViewportSize({ width: 390, height: 780 }); await y.goto(B + "/firmalar"); await Promise.all([y.waitForNavigation(), y.selectOption(".alan-sec", { index: 2 })]); bekle("telefonda alan kutudan seçilir", y.url().includes("alan=") && !(await y.isVisible(".alanlar"))); await y.setViewportSize({ width: 1366, height: 850 });
        // Alan tıklanınca şablonlar hazır; tek dokunuşla gider, istenirse her firmaya kendi ürününün tasarımı
        const giden = []; let hata = null; await y.route("**/tek-mail/gonder", r => { giden.push(Object.fromEntries([...r.request().postData().matchAll(/name="(\w+)"\r\n\r\n([\s\S]*?)\r\n--/g)].map(x => [x[1], x[2]]))); r.fulfill({ json: { hata } }); });
        const li = ad => y.locator("#tmListe li", { hasText: ad });
        await y.goto(B + "/firmalar?alan=qr-yok"); await y.screenshot({ path: shot + "/alan-hazir.png" }); await y.click("text=Hazır maillere geç"); await y.waitForLoadState();
        bekle("hazır metin satırda yazar", (await li("Deneme Restoran").locator(".tm-hazir").innerText()).startsWith("Hazır: Deneme Restoran için"));
        await li("Deneme Restoran").locator("[data-hemen]").click(); await li("Deneme Restoran").waitFor({ state: "detached" }); bekle("tek dokunuşla gider", giden.length === 1 && giden[0].templateId === "" && giden[0].subject.startsWith("Deneme Restoran için") && giden[0].body.includes("QR menü"));
        await y.goto(B + "/tek-mail"); await y.selectOption("#tmGorunum", "urun"); await y.screenshot({ path: shot + "/alan-tasarim.png", fullPage: true });
        hata = "550 deneme"; await li("Örnek Kuaför").locator("[data-hemen]").click(); await li("Örnek Kuaför").locator("[role=alert]", { hasText: "550" }).waitFor(); bekle("gitmezse nedeni yazar, firma listede kalır", (await li("Örnek Kuaför").locator("[data-hemen]").innerText()).includes("Hemen gönder")); hata = null;
        await li("Örnek Kuaför").locator("[data-hemen]").click(); await li("Örnek Kuaför").waitFor({ state: "detached" }); await li("Numune Kafe").locator("[data-hemen]").click(); await li("Numune Kafe").waitFor({ state: "detached" });
        const [k1, k2] = giden.slice(-2); bekle("her firmaya kendi tasarımı", k1.templateId && k2.templateId && k1.templateId !== k2.templateId && k1.subject.includes("randevu") && k2.subject.includes("sipariş"));
        await li("Misal Oto").locator("[data-hemen]").click(); await li("Misal Oto").waitFor({ state: "detached" }); bekle("diğer sektöre yalnız web sitesi", giden.at(-1).templateId === "" && !giden.at(-1).body.includes("QR") && giden.at(-1).body.includes("web sitesi"));
        bekle("belirsize tek dokunuş yok", (await li("Taslak Bistro").locator("[data-hemen]").count()) === 0);
        await y.reload(); for (const ad of ["Örnek Kuaför", "Deneme Restoran"]) await li(ad).locator("[data-sec]").check(); await y.click("#tsOnizle"); await y.waitForSelector("#mailOnizleModal.show"); await y.waitForTimeout(400); bekle("ürün tasarımı önizlenir", (await y.frameLocator(".mail-onizle").locator("h1").count()) === 1); await y.click("#mailOnizleModal .btn-close"); await y.waitForSelector("#mailOnizleModal", { state: "hidden" });
        giden.length = 0; await y.evaluate(() => { const x = document.getElementById("tsBekle"); x.add(new Option("0", "0")); x.value = "0"; }); await y.click("#tsBasla"); await y.waitForFunction(() => document.getElementById("tsYazi").textContent.startsWith("Bitti")); bekle("sırayla da kendi tasarımları", giden.length === 2 && giden[0].templateId !== giden[1].templateId && giden.every(x => x.templateId));
        await y.goto(B + "/tek-mail"); await y.selectOption("#tmGorunum", ""); await y.unroute("**/tek-mail/gonder");
        await y.goto(B + "/whatsapp?kim=hepsi&alan=randevu-ikisiyok"); const l = y.locator("#waListe li", { hasText: "Temsili Berber" }); let u = ""; await y.context().route("https://wa.me/**", r => { u = r.request().url(); r.fulfill({ contentType: "text/html", body: "ok" }); });
        const [pen] = await Promise.all([y.waitForEvent("popup"), l.locator("[data-wa-ac]").click()]); await pen.waitForLoadState(); await pen.close(); bekle("WhatsApp randevu mesajı", new URL(u).searchParams.get("text").includes("rendy.com.tr") && (await y.locator("#waListe li").count()) === 1);
        await l.locator(".wa-secim").selectOption({ index: 2 }); bekle("öbür ürün de seçilebilir", (await y.inputValue("#waKonu")) === "qrmenu" && (await y.inputValue("#waMesaj")).length > 50); await y.screenshot({ path: shot + "/alan-wa.png" });
    }
    // Şablon listesi: önizle, kullan; firma değişince yazı durur; kaydedilen kopya tasarımlı kalır
    const cerceve = () => m.getAttribute(".mail-onizle", "srcdoc");
    await m.goto(B + "/mail-sablonlari"); const satir = m.locator("tbody tr", { hasText: "QR Menü Tanıtımı" }).first();
    await satir.locator("[data-mail-onizle]").click(); await m.waitForSelector("#mailOnizleModal.show"); bekle("listeden şablon önizlemesi", /qrmenu-ekran\.jpg/.test(await cerceve()) && /QR kodu/.test(await cerceve())); await m.waitForTimeout(400); await m.screenshot({ path: shot + "/sablon-onizle.png" });
    await m.goto(B + "/mail-sablonlari"); await satir.locator("text=Kullan").first().click(); await m.waitForURL(/sablon=/); bekle("Kullan şablonu mail ekranında açar", (await m.inputValue("#bodyInput")).includes("QR kodu"));
    await m.fill("#bodyInput", "Elle yazdım {FirmaAdi}"); await m.selectOption("#leadSelect", { index: 1 }); bekle("firma değişince yazı silinmez", await m.inputValue("#bodyInput") === "Elle yazdım {FirmaAdi}");
    const firmaAdi = (await m.locator("#leadSelect option").nth(1).innerText()).split(" — ")[0].trim(); await m.click("#mailForm [data-mail-onizle]"); await m.waitForSelector("#mailOnizleModal.show"); bekle("önizleme seçili firmanın adıyla", (await m.locator(".mail-onizle").evaluate(x => new DOMParser().parseFromString(x.srcdoc, "text/html").body.textContent)).includes("Elle yazdım " + firmaAdi));
    await m.waitForTimeout(400); await m.click("#mailOnizleModal .btn-close"); await m.waitForTimeout(500); await m.click("[data-bs-target='#saveTemplateModal']"); await m.waitForSelector("#saveTemplateModal.show"); await m.fill("#saveTemplateModal [name=templateName]", "Mailden kopya"); await m.click("#saveTemplateModal [type=submit]"); await m.waitForURL(/sablon=/);
    await m.goto(B + "/mail-sablonlari"); bekle("mailden kaydedilen şablon tasarımlı", /Tasarımlı/.test(await m.locator("tbody tr", { hasText: "Mailden kopya" }).innerText()));
    await m.goto(B + "/mail"); await m.click("summary"); await m.selectOption("#bulkTemplate", { index: 1 }); await m.click("#bulkMailForm [data-mail-onizle]"); await m.waitForSelector("#mailOnizleModal.show"); bekle("toplu mail önizlemesi", (await m.getAttribute(".mail-onizle", "srcdoc")).length > 500); await m.waitForTimeout(400); await m.screenshot({ path: shot + "/mail-onizle.png" });
    await m.goto(B + "/mail"); await m.click("summary"); await m.selectOption("#bulkTemplate", { index: 1 }); await m.check("#bulkMailForm [name=consent]"); await m.click("#bulkMailForm button[type=submit]"); bekle("toplu gönderim başladı", m.url().includes("/gonderimler"));
    await m.waitForTimeout(3500); sql("UPDATE EmailLogs SET IsSuccess=1");
    for (const [ad, u] of [["liste", "/firmalar"], ["mail", "/mail"]]) for (const [ek, w, h] of [["", 1366, 820], ["-cep", 390, 780]]) { await m.setViewportSize({ width: w, height: h }); await m.goto(B + u); if (ad === "mail") { await m.selectOption("#templateSelect", { index: 1 }); await m.evaluate(() => { const e = document.querySelector("#templateSelect"); scrollTo(0, e.getBoundingClientRect().top + scrollY - 260); }); } await m.waitForTimeout(250); await m.screenshot({ path: `${shot}/tanitim-${ad}${ek}.png` }); }

    // Bütün ekranlar, bütün boyutlar
    const L = {
        z: ["", "iletisim", "konu/firma-bulma-programi", "firma-listesi", "firma-listesi/istanbul-dis-klinigi", "gizlilik", "kullanim-sartlari", "satis-ve-iade", "giris", "kayit", "sifremi-unuttum", "sifre-yenile?t=x", "odeme/sonuc", "odeme/sonuc?hata=1", "yok"],
        m: ["panel", "firmalar", "firmalar?search=yokboyle", "firmalar?iletisim=cep&site=yok", "firmalar/ekle", "firmalar/detay/2", "firmalar/duzenle/2", "firmalar/cop-kutusu", "firma-ara", "mail", "tek-mail", "whatsapp", "sms", "gonderimler", "gonderimler/detay/1", "mail-sablonlari", "mail-sablonlari/ekle", "sms-sablonlari", "paketim", "ayarlar", "ayarlar/mail", "ayarlar/sms", "sifre-degistir"],
        p: ["panel", "firmalar", "firmalar?alan=qr-yok", "tek-mail", "whatsapp?kim=hepsi", "ayarlar", "ayarlar/mail", "mail", "mail-sablonlari", "yonetim", "yonetim/icerik", "yonetim/marka", "yonetim/ayarlar", "yonetim/talepler", "yonetim/kayitlar", "yonetim/sektorler", "yonetim/sektorler/ekle"]
    };
    const durum = { z: undefined, m: await m.context().storageState(), p: await y.context().storageState() };
    // Masaüstü altı genişlikte bakıldığı için bölümleri aynı anda gezilir
    await Promise.all(Object.keys(BOYUTLAR).flatMap(boy => boy === "masa" ? Object.keys(L).map(n => [boy, [n]]) : [[boy, Object.keys(L)]]).map(async ([boy, bolumler]) => {
        for (const n of bolumler) {
            const s = await ac(boy, durum[n]);
            for (const u of L[n]) {
                const r = await s.goto(B + "/" + u); if (u === "") await s.waitForTimeout(2900);
                const [tasma, eksik, ham, kucuk] = await s.evaluate(() => [document.documentElement.scrollWidth - innerWidth,
                    [...document.querySelectorAll("i.ti")].filter(i => ["none", '""'].includes(getComputedStyle(i, "::before").content)).map(i => i.className).join(),
                    (document.body.innerText.match(/@[A-Za-z(][\w.]*[("]/) || document.body.innerText.match(/\{\{|undefined|System\.\w+/) || "") + "",
                    [...document.querySelectorAll("a.btn,button,.dugme,.fr-sekmeler a")].filter(e => { const k = e.getBoundingClientRect(); return innerWidth < 500 && k.width > 0 && k.height < 30; }).map(e => e.className || e.textContent.trim()).slice(0, 3).join("|")]);
                if (r.status() !== (u === "yok" ? 404 : 200) || tasma > 1 || eksik || ham || kucuk) sorun(boy, "/" + u, r.status(), "taşma", tasma, eksik, ham, "küçük:", kucuk);
                // Kutu içinde yana kaydırma ve kutudan taşan içerik; masaüstünde yaygın ekran genişliklerinin hepsinde
                for (const g of boy === "masa" ? [1024, 1280, 1366, 1536, 1920, 2560] : [0]) {
                    if (g) { await s.setViewportSize({ width: g, height: 900 }); await s.waitForTimeout(60); }
                    const kutu = await s.evaluate(() => [...document.querySelectorAll("body *")].filter(e => { const c = getComputedStyle(e); return e.clientWidth > 40 && e.scrollWidth - e.clientWidth > 2 && c.overflowX !== "visible" && c.textOverflow !== "ellipsis" && !["INPUT", "TEXTAREA", "SELECT", "IFRAME"].includes(e.tagName) && !e.closest("[data-kayar],[aria-hidden=true],pre"); })
                        .map(e => `${e.tagName}.${e.className} +${e.scrollWidth - e.clientWidth}`).slice(0, 3).concat(document.documentElement.scrollWidth - innerWidth > 1 ? ["SAYFA"] : []).join(" | "));
                    if (kutu) sorun(boy, g || "", "/" + u, "yana kayıyor:", kutu);
                    if (g === 1920) await s.screenshot({ path: `${shot}/${n}_${u.replace(/[\/?=]/g, "-") || "ana"}_1920.png` });
                }
                if (boy === "masa") await s.setViewportSize({ width: 1366, height: 850 });
                await s.screenshot({ path: `${shot}/${n}_${u.replace(/[\/?=]/g, "-") || "ana"}_${boy}.png`, fullPage: true });
            }
            await s.context().close();
        }
    }));
    console.log(sorunlar.length ? `${sorunlar.length} SORUN` : "SORUN YOK");
    await b.close(); kapat(); process.exit(sorunlar.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
