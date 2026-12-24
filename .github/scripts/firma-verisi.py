#!/usr/bin/env python3
"""Overture Maps'in açık işletme verisinden bir ilin arama dosyasını (SQLite) üretir.
Kullanım: firma-verisi.py "İstanbul" çıktı.db      Gerekenler: pyarrow, requests, shapely
          firma-verisi.py --ornek çıktı.db         denemeler için uydurma kayıtlar (ek paket istemez)
Kaynak: Overture Maps Foundation, Places (CDLA Permissive 2.0; Foursquare kayıtları Apache 2.0). Hesap ve anahtar istemez.
"""
import concurrent.futures as cf, io, os, re, sqlite3, sys, unicodedata
if "--ornek" not in sys.argv: import pyarrow as pa, pyarrow.compute as pc, pyarrow.parquet as pq, requests, shapely

KOK = "https://overturemaps-us-west-2.s3.amazonaws.com/"
# Firma olmayan ya da satış yapılamayacak yerler
HARIC = set("""atm park historic_site bridge pier lake forest mountain beach monument lighthouse castle national_park hiking_trail playground dog_park
public_plaza public_fountain geographic_entities muslim_place_of_worship christian_place_of_worship religious_organization police_station fire_station
military_site jail_or_prison courthouse embassy bus_station train_station airport package_locker cemetery island river""".split())


class Uzak(io.RawIOBase):
    """HTTP üzerinden parça parça okunan dosya; yalnızca gereken satır grupları iner."""
    def __init__(self, ad, boy): self.url, self.boy, self.yer, self.s = KOK + ad, boy, 0, requests.Session()
    def seekable(self): return True
    def readable(self): return True
    def tell(self): return self.yer
    def seek(self, o, w=0): self.yer = o if w == 0 else self.yer + o if w == 1 else self.boy + o; return self.yer
    def read(self, n=-1):
        n = self.boy - self.yer if n < 0 else n
        if n == 0: return b""
        for i in range(5):
            try:
                r = self.s.get(self.url, headers={"Range": f"bytes={self.yer}-{self.yer + n - 1}"}, timeout=90); r.raise_for_status(); break
            except requests.RequestException:
                if i == 4: raise
        self.yer += len(r.content); return r.content


def listele(**p): return requests.get(KOK, params={"list-type": "2", **p}, timeout=60).text


def oku(onek, kutu, alanlar, ulke=False):
    """Kutuyla (batı, güney, doğu, kuzey) kesişen satırlar."""
    dosyalar = re.findall(r"<Key>([^<]+)</Key>.*?<Size>(\d+)</Size>", listele(prefix=onek))
    assert dosyalar, "Veri dosyası bulunamadı: " + onek
    def bir(a):
        f = pq.ParquetFile(pa.PythonFile(Uzak(a[0], int(a[1])), "r")); m = f.metadata
        no = {m.row_group(0).column(i).path_in_schema: i for i in range(m.num_columns)}
        def st(g, c): return m.row_group(g).column(no["bbox." + c]).statistics
        gr = [g for g in range(m.num_row_groups) if st(g, "xmin").min <= kutu[2] and st(g, "xmax").max >= kutu[0] and st(g, "ymin").min <= kutu[3] and st(g, "ymax").max >= kutu[1]]
        if not gr: return None
        t = f.read_row_groups(gr, columns=[c for c in alanlar if c in f.schema_arrow.names]); b = t["bbox"].combine_chunks()
        q = pc.and_(pc.and_(pc.less_equal(b.field("xmin"), kutu[2]), pc.greater_equal(b.field("xmax"), kutu[0])), pc.and_(pc.less_equal(b.field("ymin"), kutu[3]), pc.greater_equal(b.field("ymax"), kutu[1])))
        return t.filter(q)
    with cf.ThreadPoolExecutor(8) as e: parca = [t for t in e.map(bir, dosyalar) if t is not None]
    return pa.concat_tables(parca, promote_options="default").to_pylist()


def sade(s):
    """Uygulamadaki AcikVeri.Sade ile aynı sonucu vermeli: küçük, işaretsiz harfler; noktalama yerine tek boşluk."""
    s = s.replace("İ", "i").replace("I", "i").replace("ı", "i").lower()
    s = "".join(c for c in unicodedata.normalize("NFD", s) if unicodedata.category(c) != "Mn")
    return " ".join("".join(c if c.isalnum() else " " for c in s).split())


def telefon(liste):
    for t in liste or []:
        n = re.sub(r"\D", "", t)
        n = re.sub(r"^(0090|90|0)(?=\d{10}$)", "", n)
        if re.fullmatch(r"[2-5]\d{9}", n): return f"0{n[:3]} {n[3:6]} {n[6:8]} {n[8:]}"
        if re.fullmatch(r"(444\d{4}|0?850\d{7})", n): return n
    return None


def eposta(liste):
    for e in liste or []:
        e = e.strip().lower()
        if len(e) <= 150 and re.fullmatch(r"[a-z0-9._%+-]+@[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}", e): return e
    return None


def site(liste):
    for s in liste or []:
        if re.match(r"https?://", s or "") and len(s) <= 250 and not re.search(r"//([a-z0-9-]+\.)*(facebook|instagram|twitter|x|youtube|tiktok|wa|foursquare|google)\.(com|me)\b", s, re.I): return s
    return None


def main(il, cikti):
    surum = max(re.findall(r"<Prefix>release/([^<]+)/</Prefix>", listele(prefix="release/", delimiter="/")))
    print("Overture sürümü:", surum)
    alan = oku(f"release/{surum}/theme=divisions/type=division_area/", (25.5, 35.5, 45.0, 42.5), ["bbox", "names", "subtype", "class", "country", "geometry"])
    alan = [a for a in alan if a["country"] == "TR" and a["class"] == "land" and a["names"]]
    ad = lambda a: a["names"]["primary"]
    ilg = shapely.unary_union([shapely.from_wkb(a["geometry"]) for a in alan if a["subtype"] == "region" and ad(a) == il])
    assert not ilg.is_empty, f"{il} bulunamadı"
    ic = lambda tur: [(ad(a), g) for a in alan if a["subtype"] == tur and (g := shapely.from_wkb(a["geometry"])).representative_point().within(ilg)]
    ilceler = ic("county"); mahalleler = ic("neighborhood") + ic("microhood") + ic("macrohood")
    print(len(ilceler), "ilçe,", len(mahalleler), "mahalle; alt türler:", sorted({a["subtype"] for a in alan}))

    yer = oku(f"release/{surum}/theme=places/type=place/", ilg.bounds, ["id", "bbox", "names", "taxonomy", "categories", "confidence", "phones", "websites", "emails", "addresses", "operating_status"])
    noktalar = shapely.points([(y["bbox"]["xmin"], y["bbox"]["ymin"]) for y in yer])
    def bul(bolgeler):
        agac, sonuc = shapely.STRtree([g for _, g in bolgeler]), {}
        for n, b in zip(*agac.query(noktalar, predicate="within")): sonuc.setdefault(int(n), bolgeler[b][0])
        return sonuc
    ilce, mahalle = bul(ilceler), bul(mahalleler) if mahalleler else {}

    satir, gorulen, yollar = [], set(), {}
    for i, y in sorted(enumerate(yer), key=lambda a: -(a[1]["confidence"] or 0)):
        isim = ((y["names"] or {}).get("primary") or "").strip()
        tax = y.get("taxonomy") or {}; kat = tax.get("primary") or ""
        if i not in ilce or not isim or (y["confidence"] or 0) < .5 or (y.get("operating_status") or "open") != "open" or kat in HARIC: continue
        t, w, e = telefon(y["phones"]), site(y["websites"]), eposta(y["emails"])
        if not (t or w or e): continue
        k = sade(isim); anahtar = {(k, t or e or w)} | ({("tel", t)} if t and t[1] == "5" else set())
        if anahtar & gorulen: continue
        gorulen |= anahtar
        a = (y["addresses"] or [{}])[0]
        yollar[kat] = "," + ",".join(tax.get("hierarchy") or [kat]) + ","
        mh = re.sub(r"\s+Mahallesi$", "", mahalle[i]) if i in mahalle else None
        satir.append((sade(ilce[i]), y["id"], isim[:250], " " + k[:250] + " ", kat, ilce[i], mh, sade(mh) if mh else None, ((a.get("freeform") or "").strip()[:400] or None), t, w, e, round(y["confidence"], 2)))

    # Veri beklenmedik biçimde küçülürse eskisinin yerine konmasın
    assert len(satir) > 1000 and len({s[0] for s in satir}) == len(ilceler), "Veri eksik görünüyor"
    yaz(cikti, surum, il, satir, yollar)
    say = lambda n: sum(1 for s in satir if s[n])
    print(f"{len(yer)} kayıttan {len(satir)} firma: telefon {say(9)}, site {say(10)}, e-posta {say(11)}, mahalle {say(6)}; {os.path.getsize(cikti) // 2**20} MB")


def yaz(cikti, surum, il, satir, yollar):
    if os.path.exists(cikti): os.remove(cikti)
    db = sqlite3.connect(cikti)
    db.executescript("""CREATE TABLE Firma (IlceSade TEXT NOT NULL, Id TEXT NOT NULL, Ad TEXT NOT NULL, AdSade TEXT NOT NULL, Kategori TEXT NOT NULL, Ilce TEXT NOT NULL,
        Mahalle TEXT, MahalleSade TEXT, Adres TEXT, Telefon TEXT, Site TEXT, Eposta TEXT, Guven REAL NOT NULL, PRIMARY KEY (IlceSade, Id)) WITHOUT ROWID;
        CREATE TABLE Kategori (Ad TEXT PRIMARY KEY, Yol TEXT NOT NULL); CREATE TABLE Bilgi (Ad TEXT PRIMARY KEY, Deger TEXT);""")
    db.executemany("INSERT INTO Firma VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?)", satir)
    db.executemany("INSERT INTO Kategori VALUES (?,?)", yollar.items())
    db.executemany("INSERT INTO Bilgi VALUES (?,?)", [("Surum", surum), ("Il", il), ("Sayi", str(len(satir)))])
    db.commit(); db.execute("VACUUM"); db.close()


def ornek(cikti):
    tur = [("Diş Kliniği", "dental_clinic", ",health_care,outpatient_care_facility,dental_clinic,"), ("Kahve Evi", "cafe", ",food_and_drink,casual_eatery,cafe,"), ("Mobilya", "furniture_store", ",shopping,specialty_store,furniture_store,")]
    ilk, satir = ["Örnek", "Numune", "Deneme", "Temsili", "Misal", "Taslak"], []
    for d, (ilce, mahalleler) in enumerate([("Kadıköy", ["Örnek", "Numune"]), ("Kâğıthane", ["Deneme"])]):
        for i in range(60):
            ad, kat, _ = tur[i % 3]; isim = f"{ilk[i % 6]} {ad} {i + 1}"; mh = mahalleler[i % len(mahalleler)]; t = f"0216 000 {d}{i // 10} {i % 10}0"
            satir.append((sade(ilce), f"ornek-{d}-{i}", isim, f" {sade(isim)} ", kat, ilce, mh, sade(mh), f"{mh} Mah. Deneme Sok. No: {i + 1}", t, f"https://firma{d}{i}.ornek.com" if i % 2 else None, f"bilgi{d}{i}@ornek.com" if i % 4 else None, .95))
    yaz(cikti, "2026-01-01.0", "İstanbul", satir, {k: y for _, k, y in tur})


if __name__ == "__main__":
    if sys.argv[1] == "--ornek": ornek(sys.argv[2])
    else: main(sys.argv[1], sys.argv[2])
