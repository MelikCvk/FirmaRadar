"""Yedekteki veritabanını denetler: python3 .github/scripts/db-kontrol.py <App_Data klasörü> [--duzelt]

Yedek site çalışırken alındığı için firmaradar.db / -wal / -shm farklı anlarda kopyalanmış olabilir.
Asıl kopya sağlamsa olduğu gibi bırakılır. Değilse ve uygulamanın günlük tutarlı kopyası
(yedekler/gunluk-*.db) sağlamsa, --duzelt ile asıl kopyanın yerine o konur.
Çıkış kodu: 0 kullanılabilir bir veritabanı var, 1 yok.
"""
import glob, os, shutil, sqlite3, sys, tempfile


def denetle(yol, ekler=("",)):
    if not yol or not os.path.exists(yol):
        return False, "dosya yok"
    gecici = tempfile.mkdtemp()
    try:
        for ek in ekler:
            if os.path.exists(yol + ek):
                shutil.copy(yol + ek, os.path.join(gecici, "v.db" + ek))
        c = sqlite3.connect(os.path.join(gecici, "v.db"))
        sonuc = c.execute("PRAGMA integrity_check").fetchone()[0]
        c.execute("SELECT COUNT(*) FROM Tenants").fetchone()
        c.close()
        return sonuc == "ok", sonuc[:200]
    except Exception as e:
        return False, str(e)
    finally:
        shutil.rmtree(gecici, ignore_errors=True)


kok = sys.argv[1]
asil = os.path.join(kok, "firmaradar.db")
gunluk = max(glob.glob(os.path.join(kok, "yedekler", "gunluk-*.db")), default=None)
a_ok, a_bilgi = denetle(asil, ("", "-wal", "-shm"))
g_ok, g_bilgi = denetle(gunluk)
print(f"Asıl veritabanı: {'sağlam' if a_ok else 'SORUNLU'} ({a_bilgi})")
print(f"Günlük tutarlı kopya: {'sağlam' if g_ok else 'yok/sorunlu'} ({os.path.basename(gunluk or '-')}, {g_bilgi})")
if not a_ok and not g_ok:
    print("Kullanılabilir veritabanı yok.")
    sys.exit(1)
if not a_ok and "--duzelt" in sys.argv:
    shutil.copy(gunluk, asil)
    for ek in ("-wal", "-shm"):
        if os.path.exists(asil + ek):
            os.remove(asil + ek)
    print("Asıl kopya sorunlu: yerine günlük tutarlı kopya kondu.")
