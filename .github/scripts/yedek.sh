#!/usr/bin/env bash
# Yedek ve geri yüklemenin ortak adımları. Kullanım: yedek.sh indir|sifrele|coz|yukle|firma-verisi ...
# Ortam: FTP_SERVER, FTP_USERNAME, FTP_PASSWORD, FTP_KLASORU, YEDEK_ANAHTARI
set -euo pipefail
AYAR="set ftp:ssl-force true; set ssl:verify-certificate no; set ftp:passive-mode true; set net:timeout 30; set net:max-retries 4; set net:reconnect-interval-base 15; set xfer:clobber on; set cmd:fail-exit yes"
ftp() { lftp -u "$FTP_USERNAME,$FTP_PASSWORD" -e "$AYAR; $1; bye" "$FTP_SERVER"; }
tekrar() { for i in 1 2 3; do "$@" && return 0; if [ "$i" -lt 3 ]; then echo "Deneme $i olmadı, tekrar deneniyor..." >&2; sleep "${BEKLE:-30}"; fi; done; echo "::error::3 denemede de olmadı." >&2; return 1; }

# FTP hesabı doğrudan site klasörüne de aboneliğin köküne de açılabilir
kok() {
  local liste; liste=$(tekrar ftp "cls -1 /") || return 1
  if tr -d '\r' <<< "$liste" | grep -qiE '^/?FirmaRadar\.dll$'; then echo "/"
  else
    local ad; ad=$(tr -d '\r' <<< "$liste" | sed 's|^/||; s|/$||' | grep -ixF -m1 "$FTP_KLASORU" || true)
    [ -n "$ad" ] || { echo "::error::FTP'de site klasörü bulunamadı." >&2; return 1; }
    echo "/$ad/"
  fi
}

case "$1" in
  indir) # indir <hedef klasör>: App_Data ve en yeni günlük kopya
    K=$(kok); mkdir -p "$2/App_Data/yedekler"
    tekrar ftp "mirror --parallel=2 --exclude ^yedekler/ --exclude ^firma-verisi- ${K}App_Data $2/App_Data"
    son=$(ftp "set cmd:fail-exit no; cls -1 ${K}App_Data/yedekler/" | tr -d '\r' | grep -oE 'gunluk-[0-9]{8}\.db$' | sort | tail -1 || true)
    [ -z "$son" ] || tekrar ftp "get ${K}App_Data/yedekler/$son -o $2/App_Data/yedekler/$son"
    [ -s "$2/App_Data/firmaradar.db" ] || { echo "::error::Veritabanı indirilemedi."; exit 1; }
    echo "İndirildi: $(find "$2" -type f | wc -l) dosya, $(du -sh "$2" | cut -f1)" ;;
  sifrele) # sifrele <klasör> <çıktı>
    tar -czf - -C "$2" App_Data | openssl enc -aes-256-cbc -pbkdf2 -iter 600000 -salt -pass env:YEDEK_ANAHTARI -out "$3"
    openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -pass env:YEDEK_ANAHTARI -in "$3" | tar -tzf - > /dev/null
    ls -lh "$3" ;;
  coz) # coz <dosya> <hedef klasör>
    mkdir -p "$3"
    openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -pass env:YEDEK_ANAHTARI -in "$2" | tar -xzf - -C "$3"
    [ -s "$3/App_Data/firmaradar.db" ] || { echo "::error::Yedekte veritabanı yok."; exit 1; } ;;
  yukle) # yukle <klasör>: bakım sayfası, birebir geri dönüş, bakım sayfasını kaldır. Sunucudaki günlük kopyalara dokunulmaz.
    K=$(kok)
    BAKIM=deploy/app_offline.htm; if [ -s "$2/App_Data/bakim.htm" ]; then BAKIM="$2/App_Data/bakim.htm"; fi
    tekrar ftp "put $BAKIM -o ${K}app_offline.htm"
    sleep "${BEKLE:-10}"
    sonuc=0; tekrar ftp "mirror -R --delete --overwrite --transfer-all --exclude ^yedekler/ --exclude ^firma-verisi- $2/App_Data ${K}App_Data" || sonuc=1
    [ "$sonuc" = 0 ] || { echo "::error::Geri yükleme yarım kaldı; veri karışık olmasın diye site bakım sayfasında bırakıldı. İşi yeniden çalıştırın (gerekirse 'geri-yukleme-oncesi' yedeğiyle)."; exit 1; }
    tekrar ftp "rm -f ${K}app_offline.htm"
    echo "Geri yüklendi." ;;
  firma-verisi) # firma-verisi <dosya> <ad>: ücretsiz arama verisi. Site açıkken; ad değiştiği an yeni dosya kullanılır, eskiler silinir.
    [[ "$3" =~ ^firma-verisi-[0-9A-Za-z.-]+\.db$ ]] || { echo "::error::Dosya adı hatalı: $3"; exit 1; }
    K=$(kok); A="${K}App_Data"
    tekrar ftp "put $2 -o $A/yeni-firma-verisi.tmp"
    boy=$(tekrar ftp "cls -1 --size --block-size=1 $A/" | tr -d '\r' | awk '/yeni-firma-verisi\.tmp$/ {print $1}')
    [ "$boy" = "$(stat -c%s "$2")" ] || { echo "::error::Dosya yarım yüklendi (sunucuda ${boy:-0} bayt). Eski veri kullanılmaya devam ediyor."; exit 1; }
    ftp "mv $A/yeni-firma-verisi.tmp $A/$3"
    # İlk yüklemede eski dosya yoktur; grep'in boş sonucu hata sayılmasın
    { ftp "cls -1 $A/" | tr -d '\r' | sed 's|.*/||' | grep -E '^firma-verisi-.+\.db$' | grep -vxF "$3" || true; } | while read -r eski; do
      ftp "rm $A/$eski" < /dev/null && echo "Eski veri silindi: $eski" || echo "::warning::Eski veri silinemedi (kullanımda olabilir), bir sonraki çalışmada denenir: $eski"
    done
    echo "Yüklendi: $3 ($boy bayt)" ;;
esac
